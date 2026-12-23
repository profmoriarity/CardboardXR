#!/bin/zsh
# Builds an unsigned .ipa without Unity on this Mac: copies the project to a Linux build server and
# exports the Xcode project there with Unity. With Xcode installed here, that project is fetched and
# compiled here, and the .ipa goes to ~/Downloads/CardboardXR. Without it, the export is attached to
# a prerelease of the GitHub repository and the "iOS IPA from export" workflow compiles it on a
# macOS runner and attaches the .ipa to the same release.
#   BUILD_HOST=root@1.2.3.4 BUILD_KEY=~/key.pem zsh Tools/remote_ipa.sh build-2
# Needs, once, on the server: the Unity editor for this project's version with iOS support, a signed-in
# Unity CLI with an active licence, and /root/cxr-build.sh, which runs the export and writes
# /root/cxr-build.exit and /root/cxr-build.log. Needs gh signed in here, and the current branch pushed.
set -u
P=${0:A:h:h}
TAG=${1:?"a release tag, such as build-2"}
HOST=${BUILD_HOST:?"BUILD_HOST, such as root@1.2.3.4"}
KEY=${BUILD_KEY:?"BUILD_KEY, the ssh key's path"}
# The origin remote's repository, not what gh takes a fork to mean (its parent).
REPO=${CARDBOARDXR_REPO:-$(cd $P && git remote get-url origin | sed -E 's#^.*github\.com[:/]##; s#\.git$##')}
BRANCH=$(cd $P && git rev-parse --abbrev-ref HEAD)
S=(ssh -i $KEY $HOST)

echo "== Copying the project to $HOST"
rsync -az --delete --exclude .git --exclude Library --exclude Builds --exclude Temp --exclude Logs \
    -e "ssh -i $KEY" $P/ $HOST:/root/CardboardXR/ || exit 1

echo "== Unity export"
$S 'rm -f /root/cxr-build.exit /root/cxr-build.log; nohup /root/cxr-build.sh > /root/cxr-build.out 2>&1 &'
while ! $S 'test -f /root/cxr-build.exit'; do sleep 15; done
$S 'grep -E "error CS|\[Build\] (Build|Development)" /root/cxr-build.log | sort -u | head -30'
$S 'grep -q "exit 0" /root/cxr-build.exit && grep -q "Build Succeeded" /root/cxr-build.log' || { echo "Unity export failed; see /root/cxr-build.log on the server"; exit 1; }

# With Xcode on this Mac, the app is compiled here; otherwise on a GitHub macOS runner, below.
if xcodebuild -version >/dev/null 2>&1; then
    W=${CXR_WORK:-$HOME/cxr-build}
    OUT=${CXR_OUT:-$HOME/Downloads/CardboardXR}
    mkdir -p $W/Builds $OUT
    echo "== Fetching the Xcode project"
    rsync -az --delete -e "ssh -i $KEY" $HOST:/root/CardboardXR/Builds/iOS/ $W/Builds/iOS/ || exit 1
    echo "== Xcode build here"
    # build/dd, Xcode's intermediate files (about 6 GB), stays between builds: with it, only what changed is compiled.
    cd $W && rm -rf build/CardboardXR.xcarchive Payload
    xcodebuild -project Builds/iOS/Unity-iPhone.xcodeproj -scheme Unity-iPhone -configuration Release -sdk iphoneos \
        -archivePath build/CardboardXR.xcarchive -derivedDataPath build/dd \
        CODE_SIGNING_ALLOWED=NO CODE_SIGNING_REQUIRED=NO CODE_SIGN_IDENTITY="" archive > xcodebuild.log 2>&1 ||
        { grep -E "error:" xcodebuild.log | sort -u | head -40; echo "Xcode build failed; see $W/xcodebuild.log"; exit 1; }
    mkdir Payload && cp -R build/CardboardXR.xcarchive/Products/Applications/*.app Payload/
    APP=$(ls -d Payload/*.app)
    # Unity's prebuilt framework carries the leftovers of an invalid signature, which makes the phone
    # refuse the re-signed app (0xe8008001): clear it and sign everything ad hoc.
    for framework in $APP/Frameworks/*.framework; do
        binary=$framework/${${framework:t}%.framework}
        rm -rf $framework/_CodeSignature
        if lipo -info $binary | grep -q "^Architectures in the fat file"; then
            lipo $binary -thin arm64 -output $binary.thin && mv $binary.thin $binary && chmod 755 $binary
        fi
        codesign --force --sign - --timestamp=none $framework 2>/dev/null
    done
    codesign --force --sign - --timestamp=none $APP 2>/dev/null
    codesign --verify --deep --strict $APP || { echo "The app's signature doesn't verify"; exit 1; }
    rm -f $OUT/CardboardXR-$TAG.ipa && zip -qry $OUT/CardboardXR-$TAG.ipa Payload
    rm -rf build/CardboardXR.xcarchive Payload
    echo "Done: $OUT/CardboardXR-$TAG.ipa"
    exit 0
fi

echo "== Release $TAG on $REPO"
gh release view $TAG -R $REPO >/dev/null 2>&1 ||
    gh release create $TAG -R $REPO --prerelease --target $BRANCH --title "Test build ${TAG#build-}" --notes "Unsigned test build of $BRANCH." || exit 1
ID=$(gh api repos/$REPO/releases/tags/$TAG --jq .id)
# The token goes over ssh's stdin, not its command line.
gh auth token | $S "read -r T; cd /root/CardboardXR && tar -czf /root/xcode-project.tar.gz Builds/iOS &&
    curl -sS -X POST -H \"Authorization: Bearer \$T\" -H 'Content-Type: application/gzip' \
    --data-binary @/root/xcode-project.tar.gz 'https://uploads.github.com/repos/$REPO/releases/$ID/assets?name=xcode-project.tar.gz' |
    grep -q '\"state\": *\"uploaded\"'" || { echo "Upload failed (is there already an export on this release?)"; exit 1; }

echo "== Xcode build on GitHub"
gh workflow run ios-xcode.yml -R $REPO -f tag=$TAG || exit 1
sleep 10
RUN=$(gh run list -R $REPO --workflow ios-xcode.yml -L 1 --json databaseId --jq '.[0].databaseId')
gh run watch $RUN -R $REPO --exit-status --interval 30 >/dev/null || { echo "Xcode build failed: gh run view $RUN -R $REPO --log-failed"; exit 1; }
echo "Done: https://github.com/$REPO/releases/tag/$TAG"
