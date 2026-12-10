// Loaded into Godot by tools/godot.sh (DYLD_INSERT_LIBRARIES) for the runs of agents and scripts: the game never
// becomes the active application and its window opens behind the others, so the keyboard focus stays where the
// person at the computer left it. Godot activates itself as soon as its display server starts, before any game
// script runs (measured on 10/12/2026): only code loaded with the engine can stop it.
// The window is still drawn while covered (captures and frame times measured the same), and the app runs as an
// accessory: no Dock icon, no menu bar.
#import <AppKit/AppKit.h>
#import <objc/runtime.h>

static IMP originalSetActivationPolicy;

static BOOL AccessoryPolicy(id self, SEL cmd, NSApplicationActivationPolicy policy)
{
    (void)policy;
    return ((BOOL (*)(id, SEL, NSApplicationActivationPolicy))originalSetActivationPolicy)(self, cmd, NSApplicationActivationPolicyAccessory);
}

static void NoActivation(id self, SEL cmd) { (void)self; (void)cmd; }
static void NoActivationIgnoring(id self, SEL cmd, BOOL flag) { (void)self; (void)cmd; (void)flag; }
static BOOL NoRunningActivation(id self, SEL cmd, NSApplicationActivationOptions options) { (void)self; (void)cmd; (void)options; return NO; }
static void OrderBack(id self, SEL cmd, id sender) { (void)cmd; [self orderBack:sender]; }
static void OrderBackRegardless(id self, SEL cmd) { (void)cmd; [self orderBack:nil]; }

static void Replace(Class cls, SEL sel, IMP imp)
{
    Method m = class_getInstanceMethod(cls, sel);
    if (m) method_setImplementation(m, imp);
}

__attribute__((constructor)) static void InstallNoFocus(void)
{
    Class app = [NSApplication class];
    Method policy = class_getInstanceMethod(app, @selector(setActivationPolicy:));
    if (policy) originalSetActivationPolicy = method_setImplementation(policy, (IMP)AccessoryPolicy);
    Replace(app, @selector(activateIgnoringOtherApps:), (IMP)NoActivationIgnoring);
    Replace(app, @selector(activate), (IMP)NoActivation);
    Replace([NSRunningApplication class], @selector(activateWithOptions:), (IMP)NoRunningActivation);
    Class window = [NSWindow class];
    Replace(window, @selector(makeKeyAndOrderFront:), (IMP)OrderBack);
    Replace(window, @selector(orderFront:), (IMP)OrderBack);
    Replace(window, @selector(orderFrontRegardless), (IMP)OrderBackRegardless);
}
