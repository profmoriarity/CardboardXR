using System.IO;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEditor.iOS.Xcode;
using UnityEngine;

namespace ProjectBootstrap
{
    // Links WebKit into the iPhone build, which the web windows' plugin (CardboardXRWebView.mm) needs,
    // and lets their pages load whatever a browser would.
    public class IosWebKit : IPostprocessBuildWithReport
    {
        public int callbackOrder => 10;

        public void OnPostprocessBuild(BuildReport report)
        {
            if (report.summary.platform != BuildTarget.iOS)
                return;

            var projectPath = PBXProject.GetPBXProjectPath(report.summary.outputPath);
            var project = new PBXProject();
            project.ReadFromFile(projectPath);
            project.AddFrameworkToProject(project.GetUnityFrameworkTargetGuid(), "WebKit.framework", false);
            project.AddFrameworkToProject(project.GetUnityFrameworkTargetGuid(), "Speech.framework", false);
            project.WriteToFile(projectPath);

            var plistPath = Path.Combine(report.summary.outputPath, "Info.plist");
            if (File.Exists(plistPath))
            {
                var plist = new PlistDocument();
                plist.ReadFromFile(plistPath);
                var transport = plist.root["NSAppTransportSecurity"] as PlistElementDict ?? plist.root.CreateDict("NSAppTransportSecurity");
                transport.SetBoolean("NSAllowsArbitraryLoadsInWebContent", true);
                // Typing by voice in web windows, and pages' own voice search.
                plist.root.SetString("NSMicrophoneUsageDescription", "Hears what you say so you can search and type by voice in web windows.");
                plist.root.SetString("NSSpeechRecognitionUsageDescription", "Turns what you say into text for searching and typing in web windows.");
                plist.WriteToFile(plistPath);
            }
            Debug.Log("[ProjectSetup] WebKit linked for web windows.");
        }
    }
}
