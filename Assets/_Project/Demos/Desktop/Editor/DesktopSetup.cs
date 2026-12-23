using CardboardXR.Demos;
using CardboardXR.Demos.Desktop;
using UnityEngine;

namespace ProjectBootstrap
{
    // Spaces: web windows floating in the room, and a dark floor grid for when passthrough is off.
    class DesktopSetup : DemoSetup
    {
        public override string Name => "Desktop";
        public override int Order => 5;

        public override DemoCatalog.Entry Entry => new()
        {
            Id = "desktop",
            Title = "Spaces",
            Description = "Open YouTube and web pages as windows around you. Drag a window by its bar, resize it with two hands, and make a video fill a cinema screen.",
            Tagline = "YouTube and the web in floating windows",
            Icon = "dashboard",
            Tint = new Color(0.1f, 0.42f, 0.78f),
            Requirements = new DemoRequirements(),
        };

        public override void BuildScene(string folder)
        {
            new GameObject("Desktop Demo").AddComponent<DesktopDemo>();
            var environment = DemoAssets.Environment();
            var grid = StereoBuilder.SaveAsset(DemoAssets.CreateGridTexture(), $"{folder}/Grid.asset");
            const float floorSize = 30f;
            DemoAssets.Floor(environment.transform,
                StereoBuilder.CreateMaterial("Desktop Floor", DemoAssets.Unlit, Color.white, grid, floorSize / 0.5f, folder), floorSize);
        }
    }
}
