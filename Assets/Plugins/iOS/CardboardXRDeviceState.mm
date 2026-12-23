// What iOS says about the device's state, for the logs: its thermal state, which Unity's player
// acts on without telling scripts, and the screen's maximum frame rate. DeviceState.cs is the C#
// side.

#import <Foundation/Foundation.h>
#import <UIKit/UIKit.h>

// NSProcessInfoThermalState: 0 nominal, 1 fair, 2 serious, 3 critical.
extern "C" int CardboardXR_ThermalState()
{
    return (int)[NSProcessInfo processInfo].thermalState;
}

extern "C" int CardboardXR_ScreenMaximumFramesPerSecond()
{
    return (int)[UIScreen mainScreen].maximumFramesPerSecond;
}

// A tap from the phone's haptic engine, felt through the viewer: 0 light, 1 medium, 2 heavy.
extern "C" void CardboardXR_Haptic(int style)
{
    static UIImpactFeedbackGenerator* generators[3] = { nil, nil, nil };
    if (style < 0 || style > 2)
        style = 0;
    if (generators[style] == nil)
        generators[style] = [[UIImpactFeedbackGenerator alloc] initWithStyle:(UIImpactFeedbackStyle)style];
    [generators[style] impactOccurred];
}
