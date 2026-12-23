#!/bin/zsh
# Builds an unsigned .ipa without Unity or Xcode on this Mac: copies the project to a Linux build
# server, exports the Xcode project there with Unity, attaches it to a prerelease of the GitHub
# repository, and runs the "iOS IPA from export" workflow, which compiles it on a macOS runner and
# attaches the .ipa to the same release.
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
