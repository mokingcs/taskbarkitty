using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;

namespace TaskbarKitty
{
    [StructLayout(LayoutKind.Sequential)] struct NSPoint { public double X, Y; }
    [StructLayout(LayoutKind.Sequential)] struct NSRect { public double X, Y, W, H; }

    /// <summary>A screen in points, measured from the top left of the main one.</summary>
    struct Display
    {
        public double Left, Top, Right, Bottom;
        /// <summary>Below the menu bar, and above the Dock.</summary>
        public double Ceiling, Floor;
        /// <summary>Pixels per point.</summary>
        public int Sharpness;
        public bool Has(double x, double y) { return x >= Left && x < Right && y >= Top && y <= Bottom; }
    }

    /// <summary>Everything that talks to macOS. No bindings to install: Objective-C is called directly.</summary>
    static unsafe class Mac
    {
        const string ObjC = "/usr/lib/libobjc.A.dylib", Msg = "objc_msgSend", Sys = "/usr/lib/libSystem.dylib";
        const string CF = "/System/Library/Frameworks/CoreFoundation.framework/CoreFoundation";
        const string CG = "/System/Library/Frameworks/CoreGraphics.framework/CoreGraphics";
        const string IOKit = "/System/Library/Frameworks/IOKit.framework/IOKit";

        [DllImport(ObjC)] static extern nint objc_getClass([MarshalAs(UnmanagedType.LPUTF8Str)] string name);
        [DllImport(ObjC)] static extern nint sel_registerName([MarshalAs(UnmanagedType.LPUTF8Str)] string name);
        [DllImport(ObjC)] static extern nint objc_allocateClassPair(nint parent, [MarshalAs(UnmanagedType.LPUTF8Str)] string name, nint extra);
        [DllImport(ObjC)] static extern void objc_registerClassPair(nint cls);
        [DllImport(ObjC)] static extern byte class_addMethod(nint cls, nint sel, nint code, [MarshalAs(UnmanagedType.LPUTF8Str)] string types);
        [DllImport(ObjC)] public static extern nint objc_autoreleasePoolPush();
        [DllImport(ObjC)] public static extern void objc_autoreleasePoolPop(nint pool);

        [DllImport(ObjC, EntryPoint = Msg)] static extern nint Send(nint o, nint sel);
        [DllImport(ObjC, EntryPoint = Msg)] static extern nint Send(nint o, nint sel, nint a);
        [DllImport(ObjC, EntryPoint = Msg)] static extern nint Send(nint o, nint sel, nint a, nint b);
        [DllImport(ObjC, EntryPoint = Msg)] static extern nint Send(nint o, nint sel, nint a, nint b, nint c);
        [DllImport(ObjC, EntryPoint = Msg)] static extern nint SendBool(nint o, nint sel, byte a);
        [DllImport(ObjC, EntryPoint = Msg)] static extern nint SendDouble(nint o, nint sel, double a);
        [DllImport(ObjC, EntryPoint = Msg)] static extern nint SendPoint(nint o, nint sel, NSPoint a);
        [DllImport(ObjC, EntryPoint = Msg)] static extern nint SendRect(nint o, nint sel, NSRect a);
        [DllImport(ObjC, EntryPoint = Msg)] static extern nint SendRect(nint o, nint sel, NSRect a, nint b);
        [DllImport(ObjC, EntryPoint = Msg)] static extern nint SendFrame(nint o, nint sel, NSRect a, byte display);
        [DllImport(ObjC, EntryPoint = Msg)] static extern nint SendWindow(nint o, nint sel, NSRect frame, nint style, nint backing, byte defer);
        [DllImport(ObjC, EntryPoint = Msg)] static extern nint SendTimer(nint o, nint sel, double every, nint target, nint action, nint info, byte repeats);
        [DllImport(ObjC, EntryPoint = Msg)] static extern byte SendPopUp(nint o, nint sel, nint item, NSPoint at, nint view);
        [DllImport(ObjC, EntryPoint = Msg)] static extern double GetDouble(nint o, nint sel);
        [DllImport(ObjC, EntryPoint = Msg)] static extern NSPoint GetPoint(nint o, nint sel);

        [DllImport(CF)] static extern nint CFStringCreateWithCharacters(nint alloc, char* s, nint length);
        [DllImport(CF)] static extern nint CFAutorelease(nint o);
        [DllImport(CF)] static extern void CFRelease(nint o);
        [DllImport(CF)] static extern nint CFDataCreate(nint alloc, byte* bytes, nint length);
        [DllImport(CF)] static extern nint CFArrayGetCount(nint a);
        [DllImport(CF)] static extern nint CFArrayGetValueAtIndex(nint a, nint i);
        [DllImport(CF)] static extern nint CFDictionaryGetValue(nint d, nint key);
        [DllImport(CF)] static extern byte CFNumberGetValue(nint n, nint type, double* value);

        [DllImport(CG)] static extern nint CGColorSpaceCreateDeviceRGB();
        [DllImport(CG)] static extern nint CGDataProviderCreateWithCFData(nint data);
        [DllImport(CG)] static extern void CGDataProviderRelease(nint p);
        [DllImport(CG)] static extern nint CGImageCreate(nint w, nint h, nint bits, nint bitsPerPixel, nint row, nint space, uint info, nint provider, nint decode, byte smooth, int intent);
        [DllImport(CG)] static extern void CGImageRelease(nint image);
        [DllImport(CG)] static extern nint CGWindowListCopyWindowInfo(uint options, uint relativeTo);
        [DllImport(CG)] static extern byte CGRectMakeWithDictionaryRepresentation(nint dict, NSRect* rect);
        [DllImport(CG)] static extern double CGEventSourceSecondsSinceLastEventType(int state, uint type);
        [DllImport(CG)] static extern uint CGEventSourceCounterForEventType(int state, uint type);
        [DllImport(IOKit)] static extern int IOPSGetBatteryWarningLevel();
        [DllImport(Sys)] static extern uint mach_host_self();
        [DllImport(Sys)] static extern int host_statistics(uint host, int flavor, uint* info, ref uint count);

        static readonly Dictionary<string, nint> selectors = new(), names = new();
        static nint Sel(string s) { return selectors.TryGetValue(s, out nint v) ? v : selectors[s] = sel_registerName(s); }
        static nint Class(string s) { return objc_getClass(s); }

        static nint Text(string s) { fixed (char* p = s) return CFAutorelease(CFStringCreateWithCharacters(0, p, s.Length)); }
        static string Text(nint s) { return s == 0 ? "" : Marshal.PtrToStringUTF8(Send(s, Sel("UTF8String"))) ?? ""; }

        // ---- the app ----

        static nint app, helper;
        public static bool MenuOpen { get; private set; }
        static Action tick, reopen;
        static readonly Dictionary<nint, Overlay> overlays = new();
        static readonly List<Action> choices = new();
        static Action<MacMenu> fillMenu;
        static nint space;
        static double mainHeight;

        /// <summary>Runs one of her callbacks. An exception must not reach Objective-C, which would take the app down without a word.</summary>
        static void Safely(Action what)
        {
            nint pool = objc_autoreleasePoolPush();
            try { what(); }
            catch (Exception e) { Console.Error.WriteLine(e); if (KittyApp.Testing) Environment.Exit(3); }
            objc_autoreleasePoolPop(pool);
        }

        [UnmanagedCallersOnly] static void OnTick(nint self, nint cmd, nint timer) { Safely(tick); }
        [UnmanagedCallersOnly] static void OnPick(nint self, nint cmd, nint item) { Safely(() => { int i = (int)Send(item, Sel("tag")); if (i >= 0 && i < choices.Count) choices[i](); }); }
        [UnmanagedCallersOnly] static void OnMenu(nint self, nint cmd, nint menu) { Safely(() => Fill(menu, fillMenu)); }
        [UnmanagedCallersOnly] static void OnOpen(nint self, nint cmd, nint menu) { MenuOpen = true; }
        [UnmanagedCallersOnly] static void OnClose(nint self, nint cmd, nint menu) { MenuOpen = false; }
        [UnmanagedCallersOnly] static void OnDown(nint self, nint cmd, nint e) { Safely(() => overlays[self].Down?.Invoke()); }
        [UnmanagedCallersOnly] static void OnUp(nint self, nint cmd, nint e) { Safely(() => overlays[self].Up?.Invoke()); }
        [UnmanagedCallersOnly] static void OnRight(nint self, nint cmd, nint e) { Safely(() => overlays[self].Right?.Invoke()); }
        [UnmanagedCallersOnly] static byte OnReopen(nint self, nint cmd, nint app, byte visible) { Safely(reopen); return 0; }
        [UnmanagedCallersOnly] static void OnWindowClose(nint self, nint cmd, nint note) { Safely(() => InDock = false); }
        [UnmanagedCallersOnly] static byte Yes(nint self, nint cmd, nint e) { return 1; }

        /// <param name="opened">The app was opened again, or its Dock icon clicked.</param>
        public static void Start(Action everyTick, Action<MacMenu> menu, Action opened)
        {
            NativeLibrary.Load("/System/Library/Frameworks/AppKit.framework/AppKit");
            NativeLibrary.Load("/System/Library/Frameworks/QuartzCore.framework/QuartzCore");
            tick = everyTick; fillMenu = menu; reopen = opened;
            space = CGColorSpaceCreateDeviceRGB();

            app = Send(Class("NSApplication"), Sel("sharedApplication"));
            Send(app, Sel("setActivationPolicy:"), 1);              // no Dock icon and no menu bar of its own, until her window opens

            nint c = objc_allocateClassPair(Class("NSObject"), "KittyHelper", 0);
            class_addMethod(c, Sel("tick:"), (nint)(delegate* unmanaged<nint, nint, nint, void>)&OnTick, "v@:@");
            class_addMethod(c, Sel("pick:"), (nint)(delegate* unmanaged<nint, nint, nint, void>)&OnPick, "v@:@");
            class_addMethod(c, Sel("menuNeedsUpdate:"), (nint)(delegate* unmanaged<nint, nint, nint, void>)&OnMenu, "v@:@");
            class_addMethod(c, Sel("menuWillOpen:"), (nint)(delegate* unmanaged<nint, nint, nint, void>)&OnOpen, "v@:@");
            class_addMethod(c, Sel("menuDidClose:"), (nint)(delegate* unmanaged<nint, nint, nint, void>)&OnClose, "v@:@");
            class_addMethod(c, Sel("userContentController:didReceiveScriptMessage:"), (nint)(delegate* unmanaged<nint, nint, nint, nint, void>)&OnMessage, "v@:@@");
            class_addMethod(c, Sel("applicationShouldHandleReopen:hasVisibleWindows:"), (nint)(delegate* unmanaged<nint, nint, nint, byte, byte>)&OnReopen, "B@:@B");
            class_addMethod(c, Sel("windowWillClose:"), (nint)(delegate* unmanaged<nint, nint, nint, void>)&OnWindowClose, "v@:@");
            objc_registerClassPair(c);
            helper = Send(Send(c, Sel("alloc")), Sel("init"));
            Send(app, Sel("setDelegate:"), helper);

            c = objc_allocateClassPair(Class("NSView"), "KittyView", 0);
            class_addMethod(c, Sel("mouseDown:"), (nint)(delegate* unmanaged<nint, nint, nint, void>)&OnDown, "v@:@");
            class_addMethod(c, Sel("mouseUp:"), (nint)(delegate* unmanaged<nint, nint, nint, void>)&OnUp, "v@:@");
            class_addMethod(c, Sel("rightMouseDown:"), (nint)(delegate* unmanaged<nint, nint, nint, void>)&OnRight, "v@:@");
            class_addMethod(c, Sel("acceptsFirstMouse:"), (nint)(delegate* unmanaged<nint, nint, nint, byte>)&Yes, "B@:@");
            objc_registerClassPair(c);
        }

        public static void Run()
        {
            nint timer = SendTimer(Class("NSTimer"), Sel("timerWithTimeInterval:target:selector:userInfo:repeats:"), 1 / 30.0, helper, Sel("tick:"), 0, 1);
            Send(Send(Class("NSRunLoop"), Sel("mainRunLoop")), Sel("addTimer:forMode:"), timer, Text("kCFRunLoopCommonModes"));      // also while a menu is open
            Send(app, Sel("run"));
        }

        /// <summary>System Settings > Accessibility > Display > Reduce motion.</summary>
        public static bool LessMotion { get { return (Send(Send(Class("NSWorkspace"), Sel("sharedWorkspace")), Sel("accessibilityDisplayShouldReduceMotion")) & 0xFF) != 0; } }

        /// <summary>Numbers are written with a comma here.</summary>
        public static bool DecimalComma { get { return Text(Send(Send(Class("NSLocale"), Sel("currentLocale")), Sel("decimalSeparator"))) == ","; } }

        /// <returns>Where to save it, or null.</returns>
        public static string AskWhere(string name)
        {
            nint ask = Send(Class("NSSavePanel"), Sel("savePanel"));
            Send(ask, Sel("setNameFieldStringValue:"), Text(name));
            return Send(ask, Sel("runModal")) == 1 ? Text(Send(Send(ask, Sel("URL")), Sel("path"))) : null;
        }

        /// <summary>Puts a PNG on the clipboard.</summary>
        public static bool CopyPicture(byte[] png)
        {
            nint board = Send(Class("NSPasteboard"), Sel("generalPasteboard")), data;
            fixed (byte* p = png) data = CFDataCreate(0, p, png.Length);
            Send(board, Sel("clearContents"));
            bool done = (Send(board, Sel("setData:forType:"), data, Text("public.png")) & 0xFF) != 0;
            CFRelease(data);
            return done;
        }

        // ---- the keys that work in any program. macOS tells about these and no others, and asks no permission ----

        const string Carbon = "/System/Library/Frameworks/Carbon.framework/Carbon";
        [StructLayout(LayoutKind.Sequential)] struct Pair { public uint A, B; }
        [DllImport(Carbon)] static extern int RegisterEventHotKey(uint key, uint held, Pair id, nint target, uint options, out nint made);
        [DllImport(Carbon)] static extern int UnregisterEventHotKey(nint made);
        [DllImport(Carbon)] static extern nint GetEventDispatcherTarget();
        [DllImport(Carbon)] static extern int InstallEventHandler(nint target, nint code, nint count, Pair* kinds, nint data, nint made);
        static nint hotKey;
        static Action pressed;

        [UnmanagedCallersOnly] static int OnKeys(nint next, nint e, nint data) { Safely(() => pressed()); return 0; }

        /// <returns>False when another program has them.</returns>
        public static bool UseKeys(Shortcut keys, Action then)
        {
            if (hotKey != 0) { UnregisterEventHotKey(hotKey); hotKey = 0; }
            if (keys == null) return true;
            const uint keyboard = 0x6B657962, down = 5, exclusive = 1;
            if (pressed == null) { var kind = new Pair { A = keyboard, B = down }; InstallEventHandler(GetEventDispatcherTarget(), (nint)(delegate* unmanaged<nint, nint, nint, int>)&OnKeys, 1, &kind, 0, 0); }
            pressed = then;
            uint held = ((keys.Held & Shortcut.Command) != 0 ? 0x100u : 0) | ((keys.Held & Shortcut.Shift) != 0 ? 0x200u : 0) | ((keys.Held & Shortcut.Alt) != 0 ? 0x800u : 0) | ((keys.Held & Shortcut.Ctrl) != 0 ? 0x1000u : 0);
            return RegisterEventHotKey((uint)keys.MacKey, held, new Pair { A = 0x4B495459, B = 1 }, GetEventDispatcherTarget(), exclusive, out hotKey) == 0;
        }

        public static void Quit() { Send(app, Sel("terminate:"), 0); }

        // ---- windows ----

        /// <summary>A see-through picture above everything else.</summary>
        public sealed class Overlay
        {
            readonly nint panel, view;
            uint[] shown;
            double x, y, w, h;
            nint image;
            public Action Down, Up, Right;
            public bool Visible { get; private set; }

            public Overlay(bool clickable)
            {
                const int nonActivating = 1 << 7, buffered = 2, status = 25, everySpace = 1, stationary = 16, notInCycle = 64;
                // A panel that doesn't activate, so that petting her never takes the keyboard from what is being typed.
                panel = SendWindow(Send(Class("NSPanel"), Sel("alloc")), Sel("initWithContentRect:styleMask:backing:defer:"), new NSRect { W = 10, H = 10 }, nonActivating, buffered, 0);
                SendBool(panel, Sel("setOpaque:"), 0);
                Send(panel, Sel("setBackgroundColor:"), Send(Class("NSColor"), Sel("clearColor")));
                SendBool(panel, Sel("setHasShadow:"), 0);
                SendBool(panel, Sel("setHidesOnDeactivate:"), 0);
                SendBool(panel, Sel("setCanHide:"), 0);                     // Command+H is for her window, not for her
                SendBool(panel, Sel("setReleasedWhenClosed:"), 0);
                SendBool(panel, Sel("setIgnoresMouseEvents:"), (byte)(clickable ? 0 : 1));
                Send(panel, Sel("setLevel:"), status);
                Send(panel, Sel("setCollectionBehavior:"), everySpace | stationary | notInCycle);
                view = SendRect(Send(Class("KittyView"), Sel("alloc")), Sel("initWithFrame:"), new NSRect { W = 10, H = 10 });
                SendBool(view, Sel("setWantsLayer:"), 1);
                Send(view, Sel("setLayerContentsRedrawPolicy:"), 0);        // the picture is ours, never draw over it
                Send(panel, Sel("setContentView:"), view);
                overlays[view] = this;
            }

            /// <param name="px">ARGB pixels, <paramref name="wide"/> across.</param>
            public void Show(uint[] px, int wide, double left, double top, double width, double height)
            {
                if (px != shown)
                {
                    int high = px.Length / wide;
                    nint data, provider, next;
                    fixed (uint* p = px) data = CFDataCreate(0, (byte*)p, px.Length * 4);
                    provider = CGDataProviderCreateWithCFData(data);
                    const uint argb = 4 | 2 << 12;                          // alpha first, not multiplied in, least significant byte first
                    next = CGImageCreate(wide, high, 8, 32, wide * 4, space, argb, provider, 0, 1, 0);
                    CGDataProviderRelease(provider); CFRelease(data);
                    nint fade = Class("CATransaction");
                    Send(fade, Sel("begin")); SendBool(fade, Sel("setDisableActions:"), 1);
                    Send(Send(view, Sel("layer")), Sel("setContents:"), next);
                    Send(fade, Sel("commit"));
                    if (image != 0) CGImageRelease(image);
                    image = next; shown = px;
                }
                if (left != x || top != y || width != w || height != h)
                {
                    x = left; y = top; w = width; h = height;
                    SendFrame(panel, Sel("setFrame:display:"), new NSRect { X = x, Y = mainHeight - y - h, W = w, H = h }, 1);
                }
                if (!Visible) { Visible = true; Send(panel, Sel("orderFrontRegardless")); }
            }

            public void Hide() { if (Visible) { Visible = false; Send(panel, Sel("orderOut:"), 0); } }

            string says;
            bool? catches;
            /// <summary>What it says when the mouse rests on it.</summary>
            public void Tell(string text) { if (says != text) Send(view, Sel("setToolTip:"), Text(says = text)); }

            /// <summary>Lets clicks through the clear parts of the picture. Call it often.</summary>
            public void CatchClicks(NSPoint mouse)
            {
                if (shown == null || !Visible) return;
                double u = (mouse.X - x) / w, v = (mouse.Y - y) / h;
                int wide = (int)Math.Round(Math.Sqrt(shown.Length * w / h)), high = shown.Length / wide;
                bool on = u >= 0 && v >= 0 && u < 1 && v < 1 && shown[(int)(v * high) * wide + (int)(u * wide)] >> 24 > 20;
                if (on == catches) return;
                catches = on;
                SendBool(panel, Sel("setIgnoresMouseEvents:"), (byte)(on ? 0 : 1));
            }

            public void Close() { Hide(); overlays.Remove(view); Send(panel, Sel("close")); }
        }

        // ---- her window: a page in the web view of macOS ----

        static nint window, web;
        static Action<string> heard;

        [UnmanagedCallersOnly] static void OnMessage(nint self, nint cmd, nint from, nint message) { Safely(() => heard(Text(Send(message, Sel("body"))))); }

        public static bool WindowOpen { get { return window != 0 && (Send(window, Sel("isVisible")) & 0xFF) != 0; } }

        /// <param name="got">Gets every message the page sends.</param>
        public static void MakeWindow(string title, string page, Action<string> got)
        {
            const int titled = 1, closable = 2, small = 4, resizable = 8, buffered = 2;
            NativeLibrary.Load("/System/Library/Frameworks/WebKit.framework/WebKit");
            heard = got;
            var size = new NSRect { W = 1120, H = 740 };
            window = SendWindow(Send(Class("NSWindow"), Sel("alloc")), Sel("initWithContentRect:styleMask:backing:defer:"), size, titled | closable | small | resizable, buffered, 0);
            SendBool(window, Sel("setReleasedWhenClosed:"), 0);
            Send(window, Sel("setTitle:"), Text(title));
            SendPoint(window, Sel("setContentMinSize:"), new NSPoint { X = 480, Y = 420 });
            nint set = Send(Send(Class("WKWebViewConfiguration"), Sel("alloc")), Sel("init"));
            Send(Send(set, Sel("userContentController")), Sel("addScriptMessageHandler:name:"), helper, Text("kitty"));
            web = SendRect(Send(Class("WKWebView"), Sel("alloc")), Sel("initWithFrame:configuration:"), size, set);
            Send(set, Sel("release"));
            Send(window, Sel("setContentView:"), web);
            Send(web, Sel("loadHTMLString:baseURL:"), Text(page), 0);
            Send(window, Sel("center"));
            Send(window, Sel("setDelegate:"), helper);
            MenuBar();
        }

        public static void ShowWindow()
        {
            InDock = true;
            SendBool(app, Sel("activateIgnoringOtherApps:"), 1);
            if ((Send(window, Sel("isMiniaturized")) & 0xFF) != 0) Send(window, Sel("deminiaturize:"), 0);
            Send(window, Sel("makeKeyAndOrderFront:"), 0);
            Send(window, Sel("makeFirstResponder:"), web);
        }

        /// <summary>Whether she has a Dock icon and a menu bar. Only while her window is open, also when it is minimized.</summary>
        public static bool InDock
        {
            get { return Send(app, Sel("activationPolicy")) == 0; }
            private set { if (InDock != value) Send(app, Sel("setActivationPolicy:"), value ? 0 : 1); }
        }

        public static void MinimizeWindow() { Send(window, Sel("miniaturize:"), 0); }
        /// <summary>What macOS does when the app is opened while it runs, or its Dock icon is clicked.</summary>
        public static void TestReopen() { Send(Send(app, Sel("delegate")), Sel("applicationShouldHandleReopen:hasVisibleWindows:"), app, 0); }
        public static void CloseWindow() { Send(window, Sel("close")); }
        public static void RunScript(string script) { Send(web, Sel("evaluateJavaScript:completionHandler:"), Text(script), 0); }

        /// <summary>The menu bar while her window is open. It is also what makes Command+C, V, W and the like work.</summary>
        static void MenuBar()
        {
            nint bar = Send(Send(Class("NSMenu"), Sel("alloc")), Sel("init"));
            void Add(string title, params (string Title, string Action, string Key)[] items)
            {
                nint menu = Send(Send(Class("NSMenu"), Sel("alloc")), Sel("initWithTitle:"), Text(title));
                foreach (var (name, action, key) in items)
                    Send(menu, Sel("addItem:"), Send(Send(Send(Class("NSMenuItem"), Sel("alloc")), Sel("initWithTitle:action:keyEquivalent:"), Text(name), Sel(action), Text(key)), Sel("autorelease")));
                nint item = Send(Send(Class("NSMenuItem"), Sel("alloc")), Sel("init"));
                Send(item, Sel("setSubmenu:"), menu);
                Send(bar, Sel("addItem:"), item);
            }
            Add("Taskbar Kitty", ("Hide Taskbar Kitty", "hide:", "h"), ("Quit Taskbar Kitty", "terminate:", "q"));
            Add("Edit", ("Undo", "undo:", "z"), ("Redo", "redo:", "Z"), ("Cut", "cut:", "x"), ("Copy", "copy:", "c"), ("Paste", "paste:", "v"), ("Select All", "selectAll:", "a"));
            Add("Window", ("Minimize", "performMiniaturize:", "m"), ("Close", "performClose:", "w"));
            Send(app, Sel("setMainMenu:"), bar);
        }

        // ---- what is on the screen ----

        static NSRect Rect(nint o, string key)
        {
            // Boxed, because how a rectangle comes back differs between Intel and Apple processors.
            NSRect r;
            Send(Send(o, Sel("valueForKey:"), Text(key)), Sel("getValue:size:"), (nint)(&r), sizeof(NSRect));
            return r;
        }

        public static List<Display> Displays()
        {
            var found = new List<Display>();
            nint all = Send(Class("NSScreen"), Sel("screens"));
            int n = (int)Send(all, Sel("count"));
            for (int i = 0; i < n; i++)
            {
                nint s = Send(all, Sel("objectAtIndex:"), i);
                NSRect f = Rect(s, "frame"), v = Rect(s, "visibleFrame");
                if (i == 0) mainHeight = f.H;                               // macOS measures from the bottom of the main screen
                found.Add(new Display
                {
                    Left = f.X, Right = f.X + f.W, Top = mainHeight - f.Y - f.H, Bottom = mainHeight - f.Y,
                    Ceiling = mainHeight - v.Y - v.H, Floor = mainHeight - v.Y, Sharpness = Math.Max(1, (int)Math.Round(GetDouble(s, Sel("backingScaleFactor")))),
                });
            }
            return found;
        }

        public static NSPoint Mouse()
        {
            var p = GetPoint(Class("NSEvent"), Sel("mouseLocation"));
            p.Y = mainHeight - p.Y;
            return p;
        }

        public static bool ButtonDown() { return Send(Class("NSEvent"), Sel("pressedMouseButtons")) != 0; }

        static nint Key(string s)
        {
            if (names.TryGetValue(s, out nint v)) return v;
            fixed (char* p = s) return names[s] = CFStringCreateWithCharacters(0, p, s.Length);
        }

        static double Number(nint dict, string key)
        {
            const int asDouble = 13;
            double d = 0;
            nint n = CFDictionaryGetValue(dict, Key(key));
            if (n != 0) CFNumberGetValue(n, asDouble, &d);
            return d;
        }

        /// <summary>The ordinary windows, front-most first. Needs no permission: only their places are read, not their names or contents.</summary>
        /// <param name="menuBars">Where a menu bar is showing: it goes away for a full-screen app.</param>
        public static List<Box> Windows(out List<NSRect> menuBars)
        {
            const int onScreen = 1, noDesktop = 16, menuBarLevel = 24;
            var found = new List<Box>();
            menuBars = new List<NSRect>();
            nint all = CGWindowListCopyWindowInfo(onScreen | noDesktop, 0);
            if (all == 0) return found;
            for (nint i = 0, n = CFArrayGetCount(all); i < n; i++)
            {
                nint w = CFArrayGetValueAtIndex(all, i), bounds = CFDictionaryGetValue(w, Key("kCGWindowBounds"));
                NSRect r;
                if (bounds == 0 || CGRectMakeWithDictionaryRepresentation(bounds, &r) == 0) continue;
                int layer = (int)Number(w, "kCGWindowLayer");
                if (layer == menuBarLevel) menuBars.Add(r);
                if (layer != 0 || r.W < 60 || r.H < 40 || Number(w, "kCGWindowAlpha") < .1 || (int)Number(w, "kCGWindowOwnerPID") == Environment.ProcessId) continue;
                found.Add(new Box { Id = 1 + (long)Number(w, "kCGWindowNumber"), Left = (int)r.X, Top = (int)r.Y, Right = (int)(r.X + r.W), Bottom = (int)(r.Y + r.H) });
            }
            CFRelease(all);
            return found;
        }

        // ---- the rest of the Mac ----

        public static double IdleSeconds() { return CGEventSourceSecondsSinceLastEventType(0, uint.MaxValue); }

        static uint keys;

        /// <summary>How many keys were pressed since last time. macOS keeps count, and doesn't say which they were.</summary>
        public static int KeyPresses()
        {
            const uint keyDown = 10;
            uint now = CGEventSourceCounterForEventType(0, keyDown), before = keys;
            keys = now;
            return before == 0 || now < before ? 0 : (int)Math.Min(20, now - before);
        }

        public static bool LowBattery() { return IOPSGetBatteryWarningLevel() > 1; }

        public static void ProcessorTime(out double idle, out double all)
        {
            uint* t = stackalloc uint[4];           // user, system, idle, nice
            uint n = 4;
            idle = all = 0;
            if (host_statistics(mach_host_self(), 3, t, ref n) != 0) return;
            idle = t[2]; all = (double)t[0] + t[1] + t[2] + t[3];
        }

        static nint sound;
        public static void Play(byte[] wav)
        {
            Hush();
            nint data;
            fixed (byte* p = wav) data = CFDataCreate(0, p, wav.Length);
            sound = Send(Send(Class("NSSound"), Sel("alloc")), Sel("initWithData:"), data);
            CFRelease(data);
            if (sound != 0) Send(sound, Sel("play"));
        }

        public static void Hush()
        {
            if (sound == 0) return;
            Send(sound, Sel("stop")); Send(sound, Sel("release"));
            sound = 0;
        }

        // ---- something soft while you study: NSSound leaves a gap each time round, AVAudioPlayer doesn't ----

        static nint hum;
        static int humKind, humLoud;
        static bool humWaits;
        /// <summary>She says something herself until then, and the rain waits.</summary>
        public static DateTime Speaks;
        public static bool Humming { get { return hum != 0 && (Send(hum, Sel("isPlaying")) & 0xFF) != 0; } }

        /// <param name="kind">One of the <see cref="Ambience.Kinds"/>, 0 for silence. Call this all the time.</param>
        public static void Hum(int kind, int loudness)
        {
            if (kind != humKind || kind != 0 && loudness != humLoud)
            {
                if (hum != 0) { Send(hum, Sel("stop")); Send(hum, Sel("release")); hum = 0; }
                humKind = kind; humLoud = loudness; humWaits = false;
                if (kind != 0 && NativeLibrary.TryLoad("/System/Library/Frameworks/AVFoundation.framework/AVFoundation", out _))
                {
                    var wav = Ambience.Wav(kind, loudness);
                    nint data;
                    fixed (byte* p = wav) data = CFDataCreate(0, p, wav.Length);
                    hum = Send(Send(Class("AVAudioPlayer"), Sel("alloc")), Sel("initWithData:error:"), data, 0);
                    CFRelease(data);
                    if (hum != 0) { Send(hum, Sel("setNumberOfLoops:"), -1); Send(hum, Sel("play")); }
                }
            }
            bool wait = DateTime.UtcNow < Speaks;
            if (hum == 0 || wait == humWaits) return;
            humWaits = wait;
            Send(hum, Sel(wait ? "pause" : "play"));
        }

        // ---- menus ----

        static nint statusItem;
        public static void ShowIcon()
        {
            nint bar = Send(Class("NSStatusBar"), Sel("systemStatusBar"));
            statusItem = Send(SendDouble(bar, Sel("statusItemWithLength:"), -1), Sel("retain"));
            Send(Send(statusItem, Sel("button")), Sel("setTitle:"), Text("\U0001F431"));
            nint menu = Send(Send(Class("NSMenu"), Sel("alloc")), Sel("init"));
            Send(menu, Sel("setDelegate:"), helper);            // it is filled each time it opens
            Send(statusItem, Sel("setMenu:"), menu);
        }

        static void Fill(nint menu, Action<MacMenu> with)
        {
            choices.Clear();
            Send(menu, Sel("removeAllItems"));
            with(new MacMenu(menu));
        }

        /// <summary>Fills a menu without opening it, which would wait for a click.</summary>
        public static void TestMenu(Action<MacMenu> with)
        {
            nint menu = Send(Send(Class("NSMenu"), Sel("alloc")), Sel("init"));
            Fill(menu, with);
            if (new MacMenu(menu).Count < 8 || choices.Count < 18) throw new InvalidOperationException("the menu is not complete");
            Send(menu, Sel("release"));
        }

        /// <summary>Opens a menu at the mouse.</summary>
        public static void PopUp(Action<MacMenu> with)
        {
            nint menu = Send(Send(Send(Class("NSMenu"), Sel("alloc")), Sel("init")), Sel("autorelease"));
            Fill(menu, with);
            MenuOpen = true;
            SendPopUp(menu, Sel("popUpMenuPositioningItem:atLocation:inView:"), 0, GetPoint(Class("NSEvent"), Sel("mouseLocation")), 0);
            MenuOpen = false;
        }

        public sealed class MacMenu
        {
            readonly nint menu;
            public MacMenu(nint menu) { this.menu = menu; }
            public int Count { get { return (int)Send(menu, Sel("numberOfItems")); } }

            nint New(string title, nint action)
            {
                nint item = Send(Send(Class("NSMenuItem"), Sel("alloc")), Sel("initWithTitle:action:keyEquivalent:"), Text(title), action, Text(""));
                Send(menu, Sel("addItem:"), item);
                return Send(item, Sel("autorelease"));
            }

            public void Add(string title, Action click, bool ticked = false)
            {
                nint item = New(title, Sel("pick:"));
                Send(item, Sel("setTarget:"), helper);
                Send(item, Sel("setTag:"), choices.Count);
                Send(item, Sel("setState:"), ticked ? 1 : 0);
                choices.Add(click);
            }

            /// <summary>A line of text, not something to choose.</summary>
            public void Note(string text) { New(text, 0); }

            public void Line() { Send(menu, Sel("addItem:"), Send(Class("NSMenuItem"), Sel("separatorItem"))); }

            public MacMenu Group(string title)
            {
                nint sub = Send(Send(Send(Class("NSMenu"), Sel("alloc")), Sel("init")), Sel("autorelease"));
                Send(New(title, 0), Sel("setSubmenu:"), sub);
                return new MacMenu(sub);
            }
        }

        /// <summary>A question with a button for each answer.</summary>
        /// <returns>Which one.</returns>
        public static int Choose(string question, string[] answers)
        {
            nint alert = Send(Send(Class("NSAlert"), Sel("alloc")), Sel("init"));
            Send(alert, Sel("setMessageText:"), Text(question));
            foreach (string a in answers) Send(alert, Sel("addButtonWithTitle:"), Text(a));
            SendBool(app, Sel("activateIgnoringOtherApps:"), 1);
            int chosen = (int)Send(alert, Sel("runModal")) - 1000;
            Send(alert, Sel("release"));
            return chosen >= 0 && chosen < answers.Length ? chosen : -1;
        }

        /// <returns>What was typed, which may be nothing, or null when nothing should change.</returns>
        public static string Ask(string question, string now, int longest = 20)
        {
            nint alert = Send(Send(Class("NSAlert"), Sel("alloc")), Sel("init"));
            Send(alert, Sel("setMessageText:"), Text(question));
            Send(alert, Sel("addButtonWithTitle:"), Text("OK"));
            Send(alert, Sel("addButtonWithTitle:"), Text("Cancel"));
            nint box = SendRect(Send(Class("NSTextField"), Sel("alloc")), Sel("initWithFrame:"), new NSRect { W = 220, H = 24 });
            Send(box, Sel("setStringValue:"), Text(now));
            Send(alert, Sel("setAccessoryView:"), box);
            SendBool(app, Sel("activateIgnoringOtherApps:"), 1);
            Send(Send(alert, Sel("window")), Sel("setInitialFirstResponder:"), box);
            string typed = Send(alert, Sel("runModal")) == 1000 ? Text(Send(box, Sel("stringValue"))).Trim() : null;
            Send(box, Sel("release")); Send(alert, Sel("release"));
            return typed != null && typed.Length > longest ? typed.Substring(0, longest) : typed;
        }
    }
}
