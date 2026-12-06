// Gunplay for GTA IV (ScriptHookDotNet script): a tight over-the-shoulder aim camera, per-weapon reticles, a Focus
// ability (slow motion, vitals on the people you could shoot, vital shots), health / Focus bars and a kill camera.
// Files: scripts\Gunplay.cs (+ optional Gunplay.ini), update\pc\textures\gunplay.wtd, update\pc\textures\hud.wtd.
// The camera only ever moves ALONG the game's own aim ray (and changes the field of view), so the centre of the
// screen stays exactly where the game shoots.
using System;
using System.IO;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.Runtime.InteropServices;
using GTA;
using GTA.Native;

public class Gunplay : Script
{
    // ------------------------------------------------------------------ settings (scripts\Gunplay.ini overrides)
    bool EnableCamera = true, EnableReticle = true, EnableBars = true, EnableFocus = true, EnableVitals = true;
    bool EnableKillCam = true, VitalShots = true, EnemyLight = false, HitMarkers = true;
    float KeepBehind = 0.5f;         // metres the camera always stays behind Niko's head (along the aim ray)
    const float AimCamBehind = 0.69f;   // where the game's own aim camera sits behind his head (measured: pistol, shotgun, rifle)
    float AimDolly = -0.75f; bool aimSide, dbgDraw = true, testNoHelp; float RifleDolly = -0.30f; bool IdleDot = true, LockOn = false, lockErr; double nextLockSet; const double HitMarkTime = 0.24;         // metres the camera moves along the aim ray while aiming (+ in, - back)
    float FocusDolly = -0.21f;       // ... and in Focus
    float AimFov = 1.0f, FocusFov = 0.92f;           // field-of-view multipliers (above 1 = wider)
    float FocusScale = 0.35f;        // game speed in Focus
    float FocusSeconds = 7.0f;       // a full bar lasts this long (real seconds)
    float FocusShotCost = 0.06f;     // each shot in Focus costs this share of the bar
    float FocusRefillSeconds = 30f;  // empty -> full when left alone
    float FocusKillGain = 0.12f, FocusVitalGain = 0.10f;
    int FocusKey = 0x14;             // Caps Lock
    int FocusKey2 = 0;               // a second key (0 = none)
    int PadFocus = 0x0080;           // XInput button mask: right stick click
    float KillCamChance = 0.25f, KillCamCooldown = 25f, KillCamSeconds = 1.9f, KillCamScale = 0.22f, KillCamMinDist = 4.5f;
    float ReticleScale = 1.0f, BarsX = 0.0328f, BarsY = 0.0333f;
    bool EnableWheel = true, EnableItems = true, WheelForce;      // WheelForce (Wheel = 2): keep this wheel even when another wheel mod is loaded
    int WheelKey = 0x09;             // Tab
    int PadWheel = 0x0100;           // XInput mask: LB
    float WheelScale = 0.12f;        // game speed while the wheel is open
    float WheelHold = 0.25f;         // seconds the button is held before it opens (a shorter tap holsters)
    int WheelFont = 4; float WheelText = 1.0f, WheelTextUp = 0.0f;

    // ------------------------------------------------------------------ language (Language = en | vi in Gunplay.ini)
    // Vietnamese texts are written as \u escapes so this file stays plain ASCII whatever encoding the script compiler assumes.
    // "SHOTGUN" and the weapon names themselves are deliberately not translated.
    int ViFont = 0;      // the game font that carries the Vietnamese letters (ViFont = n in Gunplay.ini; the Vietnamese font mod redraws some fonts, not 6)
    int WheelFontId { get { return Lang == "vi" ? ViFont : 6; } }
    bool MixedCase { get { return Lang == "vi" && ViFont != 6; } }      // a font with small letters: texts are not shouted in capitals
    static string Sentence(string t)
    {
        if (string.IsNullOrEmpty(t)) return t;
        string lo = t.ToLowerInvariant(); char u = char.ToUpperInvariant(lo[0]);
        if (u < 0x80 || GX.ContainsKey(u)) lo = u.ToString() + lo.Substring(1);
        return lo;
    }
    string Lang = "vi"; static readonly Dictionary<string, string> VI = MakeVI();
    static Dictionary<string, string> MakeVI()
    {
        Dictionary<string, string> d = new Dictionary<string, string>();
        d["WEAPONS"] = "V\u0168 KH\u00cd";
        d["ITEMS"] = "V\u1eacT PH\u1ea8M";
        d["SIDEARM"] = "S\u00daNG NG\u1eaeN";
        d["SMG"] = "S\u00daNG TI\u1ec2U LI\u00caN";
        d["RIFLE"] = "S\u00daNG TR\u01af\u1edcNG";
        d["SNIPER"] = "S\u00daNG B\u1eaeN T\u1ec8A";
        d["HEAVY"] = "S\u00daNG H\u1ea0NG N\u1eb6NG";
        d["THROWN"] = "V\u0168 KH\u00cd N\u00c9M";
        d["MELEE"] = "C\u1eacN CHI\u1ebeN";
        d["MACHINE GUN"] = "S\u00daNG M\u00c1Y";
        d["BODY ARMOUR"] = "\u00c1O GI\u00c1P";
        d["MED KIT"] = "H\u1ed8P C\u1ee8U TH\u01af\u01a0NG";
        d["HEADWEAR"] = "M\u0168";
        d["EYEWEAR"] = "K\u00cdNH";
        d["FLASHLIGHT"] = "\u0110\u00c8N PIN";
        d["GLOVES"] = "G\u0102NG TAY";
        d["PROTECTION"] = "B\u1ea2O H\u1ed8";
        d["HEALTH"] = "S\u1ee8C KH\u1eceE";
        d["CLOTHING"] = "TRANG PH\u1ee4C";
        d["EQUIPMENT"] = "TRANG B\u1eca";
        d["ON"] = "B\u1eacT";
        d["OFF"] = "T\u1eaeT";
        d["N/A"] = "KH\u00d4NG C\u00d3";
        d["EMPTY"] = "TR\u1ed0NG";
        d["UNARMED"] = "TAY KH\u00d4NG";
        return d;
    }
    // Language = vi : Vietnamese as the Vietnamese font mod stores it (its codes were read from american.gxt: the game has no
    //   Unicode; the accented letters live in the spare byte codes 0x80-0xFF and a few ASCII ones: ^ ` | [ ] );
    //   Language = plain : Vietnamese without accents (always readable);  Language = en : English.
    static readonly Dictionary<char, byte> GX = MakeGX();
    static Dictionary<char, byte> MakeGX()
    {
        Dictionary<char, byte> d = new Dictionary<char, byte>();
        d['\u00e0'] = 0xE0;
        d['\u00e1'] = 0xE1;
        d['\u1ea3'] = 0xB0;
        d['\u00e3'] = 0x98;
        d['\u1ea1'] = 0xB1;
        d['\u0103'] = 0x9A;
        d['\u1eb1'] = 0xC5;
        d['\u1eaf'] = 0xAE;
        d['\u1eb3'] = 0xCB;
        d['\u1eb5'] = 0x5D;
        d['\u1eb7'] = 0x9B;
        d['\u00e2'] = 0xE2;
        d['\u1ea7'] = 0x97;
        d['\u1ea5'] = 0x5E;
        d['\u1ea9'] = 0x9E;
        d['\u1eab'] = 0x9C;
        d['\u1ead'] = 0x99;
        d['\u00e8'] = 0xE8;
        d['\u00e9'] = 0xE9;
        d['\u1ebb'] = 0x60;
        d['\u1ebd'] = 0xA8;
        d['\u1eb9'] = 0x95;
        d['\u00ea'] = 0xEA;
        d['\u1ec1'] = 0x96;
        d['\u1ebf'] = 0xB6;
        d['\u1ec3'] = 0xB3;
        d['\u1ec5'] = 0xC2;
        d['\u1ec7'] = 0xC3;
        d['\u00ec'] = 0xEC;
        d['\u00ed'] = 0xED;
        d['\u1ec9'] = 0x7C;
        d['\u1ecb'] = 0x91;
        d['\u00f2'] = 0xF2;
        d['\u00f3'] = 0xF3;
        d['\u1ecf'] = 0xE7;
        d['\u00f5'] = 0xBF;
        d['\u1ecd'] = 0xBB;
        d['\u00f4'] = 0xF4;
        d['\u1ed3'] = 0xBC;
        d['\u1ed1'] = 0xA9;
        d['\u1ed5'] = 0xC6;
        d['\u1ed7'] = 0xBE;
        d['\u1ed9'] = 0xC7;
        d['\u01a1'] = 0xBD;
        d['\u1edd'] = 0xC0;
        d['\u1edb'] = 0xAA;
        d['\u1edf'] = 0xC9;
        d['\u1ee1'] = 0xBA;
        d['\u1ee3'] = 0xB9;
        d['\u00f9'] = 0xF9;
        d['\u00fa'] = 0xFA;
        d['\u1ee7'] = 0xB8;
        d['\u0169'] = 0x5B;
        d['\u1ee5'] = 0xB5;
        d['\u01b0'] = 0xF1;
        d['\u1eeb'] = 0xC4;
        d['\u1ee9'] = 0xB2;
        d['\u1eed'] = 0xB4;
        d['\u1eef'] = 0xCC;
        d['\u1ef1'] = 0xC8;
        d['\u1ef3'] = 0xC1;
        d['\u00fd'] = 0xFD;
        d['\u1ef9'] = 0xAF;
        d['\u0111'] = 0xA5;
        d['\u0129'] = 0xA0;
        d['\u1ef5'] = 0xB7;
        d['\u0110'] = 0x90;
        d['\u01a0'] = 0x8F;
        d['\u1ed4'] = 0x92;
        d['\u1ee6'] = 0xA4;
        d['\u1edc'] = 0xA3;
        d['\u1eea'] = 0x94;
        d['\u00dd'] = 0xA1;
        d['\u1ed0'] = 0xA2;
        d['\u1ede'] = 0xA6;
        d['\u1ea2'] = 0x9F;
        d['\u00d4'] = 0xD4;
        d['\u00c2'] = 0xF6;
        d['\u0102'] = 0x9D;
        d['\u00ca'] = 0x93;
        d['\u1eda'] = 0xAD;
        return d;
    }
    readonly Dictionary<string, string> gxCache = new Dictionary<string, string>();
    static char Plain(char c)
    {
        if (c == '\u0111') return 'd'; if (c == '\u0110') return 'D';
        try { string n = c.ToString().Normalize(System.Text.NormalizationForm.FormD); if (n.Length > 0 && n[0] < 0x80) return n[0]; } catch { }
        return '?';
    }
    string Gx(string s)
    {
        try { return GxInner(s); } catch (Exception ex) { if (!gxErr) { gxErr = true; Log("text encoding: " + ex.Message); } return s; }
    }
    bool gxErr;
    string GxInner(string s)
    {
        if (s == null || Lang == "en") return s;
        string r; if (gxCache.TryGetValue(s, out r)) return r;
        byte[] b = new byte[s.Length];
        for (int i = 0; i < s.Length; i++)
        {
            char c = s[i]; byte v;
            if (c < 0x80) { b[i] = (byte)c; continue; }
            if (Lang == "vi")
            {
                if (GX.TryGetValue(c, out v)) { b[i] = v; continue; }
                char lc = char.ToLowerInvariant(c);      // no capital glyph in the font: its small letter
                if (lc != c && GX.TryGetValue(lc, out v)) { b[i] = v; continue; }
            }
            b[i] = (byte)Plain(c);
        }
        r = Lang == "vi" ? System.Text.Encoding.Default.GetString(b) : System.Text.Encoding.ASCII.GetString(b);      // the script API sends text through the ANSI code page: these bytes come out unchanged
        gxCache[s] = r; return r;
    }
    string T(string s) { if (Lang == "en" || s == null) return s; string r; if (!VI.TryGetValue(s, out r)) r = s; if (MixedCase) r = Sentence(r); return Gx(r); }

    // ------------------------------------------------------------------ state
    readonly Stopwatch sw = Stopwatch.StartNew();
    readonly Random rng = new Random();
    readonly string gameDir, logFile;
    double now, last; int frame, errs;
    float aspect = 16f / 9f;
    int txd = -1; bool texTried;
    int tDot, tRing, tBrk, tCross, tGlow, tVig, tHeart, tEye;

    float aimT, focusT, barsT, dolly, zoom = 1f, punch, timeScale = 1f;
    bool focus; float meter = 1f; double focusCooldown, focusAimLost = -1, emptyFlash = -99, showBarsUntil = -99;
    bool fkPrev, focusPadPress, toggleByPad;
    int lastClip = -1, lastWeapon = -1; double lastShot = -99, lastHealthDrop = -99; int lastHealth = -1;

    int aimCam, killCam; bool aimCamOn;
    Vector3 viewPos, viewDir, viewRight, viewUp; float viewFov = 45f;
    Vector3 gamePos, gameDir2, gameRot; float gameFov = 45f; int camSrc; string stage = "";

    class Trk
    {
        public Ped ped; public int key; public double seen, hitTime = -99, fleeAt = -1, armedSeen = -99; public bool dead, armed, hostile, incap, cop, mission;
        public float dist; public int zone;
    }
    readonly Dictionary<int, Trk> trk = new Dictionary<int, Trk>();
    readonly List<Trk> live = new List<Trk>(); readonly List<Trk> pending = new List<Trk>(); bool onPed, onPedPrev, smg, ducking; float ringT, bloom, moveT; int tRing2, tBrk2, tRing3, tRing4, tArcL, tArcR, tCross2, style, resW = 1920, resH = 1080; double onPedAt = -99;
    static readonly Bone[] AB = { Bone.Head, Bone.Spine3, Bone.Spine, Bone.Pelvis, Bone.LeftThigh, Bone.RightThigh, Bone.LeftCalf, Bone.RightCalf, Bone.LeftFoot, Bone.RightFoot, Bone.LeftUpperarm, Bone.RightUpperarm, Bone.LeftForearm, Bone.RightForearm };
    double nextScan; int myKey;

    const int Z_NONE = 0, Z_KILL = 1, Z_ARM = 2, Z_LEG = 3;
    int shotKey; int shotZone; double shotTime = -99; bool shotFocus;
    int aimZone; int aimKey;

    double hitMarkAt = -99; int hitMarkKind;        // 0 = hit (white), 1 = incapacitated (yellow), 2 = killed (red)

    bool kcOn; double kcEnd, lastKillCam = -99; Vector3 kcPos, kcDrift, kcLook; Ped kcVictim; bool kcSetInv;

    bool test, dbg, testGod, testAim; int testLines; float backOk;

    // weapon wheel: eight slots, clockwise from the top
    static readonly WeaponSlot[] WSlot = { WeaponSlot.Handgun, WeaponSlot.SMG, WeaponSlot.Rifle, WeaponSlot.Sniper, WeaponSlot.Heavy, WeaponSlot.Thrown, WeaponSlot.Melee, WeaponSlot.Shotgun };
    static readonly string[] WCat = { "SIDEARM", "SMG", "RIFLE", "SNIPER", "HEAVY", "THROWN", "MELEE", "SHOTGUN" };
    // the word under the name: what kind of gun it is (not only the wheel slot it sits in: the M249 is a rifle-slot machine gun)
    static string WKind(int t, int slot)
    {
        switch (t)
        {
            case 0: case 1: case 2: case 3: case 24: return "MELEE";
            case 7: case 9: case 27: case 29: return "SIDEARM";
            case 10: case 11: case 22: case 26: case 30: case 31: return "SHOTGUN";
            case 12: case 13: case 32: case 33: return "SMG";
            case 14: case 15: return "RIFLE";
            case 34: return "MACHINE GUN";
            case 16: case 17: case 35: return "SNIPER";
            case 18: case 21: return "HEAVY";
            case 4: case 5: case 28: case 36: return "THROWN";
        }
        return WCat[slot];
    }
    static readonly float[] WX = { 0f, 0.213f, 0.2685f, 0.213f, 0f, -0.213f, -0.2685f, -0.213f };      // slot centres, fractions of the screen height
    static readonly float[] WY = { -0.252f, -0.157f, 0f, 0.157f, 0.252f, 0.157f, 0f, -0.157f };
    readonly int[] wType = new int[8], wClip = new int[8], wAmmo = new int[8], wTex = new int[8];
    bool wheelOn, wkPrev, wheelCamOff, testWheel, fontPage; double wkDownAt = -1; float wheelT, wvx, wvy; int wheelSel = -1, lastGunType = -1, tGrad, tCircle;
    XPad pad; bool padOk; int swapMode = 2; bool mcam; bool swapHold, swapLeft; double swapAt; Vector3 holdPos, holdDir, holdRot; float holdFov; double nextDbgLog; readonly List<Ped> testPeds = new List<Ped>();

    // ------------------------------------------------------------------ input (keyboard key state + pad, read directly)
    // (further down)

    // the ITEMS tab: what Niko carries besides guns
    const int IT_ARMOUR = 0, IT_MED = 1, IT_HAT = 2, IT_GLASSES = 3, IT_TORCH = 4, IT_GLOVES = 5;
    static readonly int[] ISlot = { IT_ARMOUR, IT_MED, IT_HAT, -1, IT_TORCH, -1, IT_GLASSES, IT_GLOVES };      // per wheel slot, clockwise from the top
    static readonly string[] IName = { "BODY ARMOUR", "MED KIT", "HEADWEAR", "EYEWEAR", "FLASHLIGHT", "GLOVES" };
    static readonly string[] ICat = { "PROTECTION", "HEALTH", "CLOTHING", "CLOTHING", "EQUIPMENT", "CLOTHING" };
    readonly int[] iTex = new int[6]; int glovesWanted = -1; bool glovesApplied;
    int wheelTab, armourKits = 2, medKits = 2, hatIdx = -1, glassIdx = -1; bool torchOn, tabPrev, q1Prev, q2Prev, savePrev, saveInit; double nextSaveCheck;
    int ItemMax = 2;                 // kits carried at most (restocked by saving at a safehouse)
    int TabKey = 0x51;               // Q: WEAPONS <-> ITEMS while the wheel is open
    int PadTab = 0x0200;             // RB
    float TorchRange = 10f, TorchPower = 10f;
    double focusOnAt = -99; float aimBaseFov; bool camLog, ShotKick; double focusToggleAt = -99; Vehicle testCar; Bone steerBone = Bone.Head; Ped steerPed; float steerSx = 1f, steerSy = 1f, steerEx, steerEy; double steerCheck;
    [DllImport("user32.dll")] static extern short GetAsyncKeyState(int vk);
    [DllImport("user32.dll")] static extern IntPtr GetForegroundWindow();
    [DllImport("user32.dll")] static extern uint GetWindowThreadProcessId(IntPtr h, out uint pid);
    [StructLayout(LayoutKind.Sequential)] struct XPad { public ushort buttons; public byte lt, rt; public short lx, ly, rx, ry; }
    [StructLayout(LayoutKind.Sequential)] struct XState { public uint packet; public XPad pad; }
    [DllImport("xinput9_1_0.dll", EntryPoint = "XInputGetState")] static extern uint XInputGetState(uint index, out XState st);
    // the first connected controller in any XInput slot. Only slot 0 was read: a pad that Windows, Steam Input or DS4Windows
    // put in slot 2-4 gave no aim (no reticle), no Focus and no wheel (Nexus, Roforme: "the gun reticle sometimes does not
    // appear"). An empty slot is slow to ask, so the others are scanned every 2 s.
    int padSlot = -1; double padScanAt;
    bool PadRead(out XState st)
    {
        st = new XState();
        if (padSlot >= 0) { if (XInputGetState((uint)padSlot, out st) == 0) return true; Log("controller in XInput slot " + padSlot + " gone"); padSlot = -1; }
        if (now < padScanAt) return false;
        padScanAt = now + 2.0;
        for (uint i = 0; i < 4; i++) if (XInputGetState(i, out st) == 0) { padSlot = (int)i; Log("controller in XInput slot " + i); return true; }
        return false;
    }
    [DllImport("kernel32.dll")] static extern IntPtr GetProcAddress(IntPtr m, string n);
    [DllImport("GunplayMirror.asi", CallingConvention = CallingConvention.Cdecl)] static extern int GM_Set(int on, int ped, int flags, float px, float py, float pz);
    bool mirBroken, mirLeft, mirWas, wasOnFoot = true, hudOff, hudOffWas, phoneUp; int mirMode = 1, mirDbg, mirState; float camSide, retUp, DriveByUp = 0.0403f; double nextHudCheck;      // mirMode: 0 off, 1 with the left-shoulder camera, 2 always (tests)
    [DllImport("kernel32.dll")] static extern bool VirtualProtect(IntPtr a, UIntPtr size, uint prot, out uint old);
    [UnmanagedFunctionPointer(CallingConvention.StdCall)] delegate uint XGetFn(uint idx, IntPtr state);
    static XGetFn fakeFn; static readonly List<IntPtr> fakeAt = new List<IntPtr>(); static readonly List<byte[]> fakeOld = new List<byte[]>();
    static ushort fkButtons; static byte fkLt, fkRt; static short fkRx, fkRy, fkLy; static int fkPacket; double padTapEnd = -1, rtTapEnd = -1; ushort padTapMask;
    static uint FakePad(uint idx, IntPtr st)
    {
        if (idx != 0) return 1167;          // not connected
        Marshal.WriteInt32(st, 0, ++fkPacket); Marshal.WriteInt16(st, 4, (short)fkButtons); Marshal.WriteByte(st, 6, fkLt); Marshal.WriteByte(st, 7, fkRt);
        Marshal.WriteInt16(st, 8, 0); Marshal.WriteInt16(st, 10, fkLy); Marshal.WriteInt16(st, 12, fkRx); Marshal.WriteInt16(st, 14, fkRy);
        return 0;
    }
    void FakePadOn()            // the function's first bytes become a jump to FakePad; FakePadOff puts them back
    {
        if (fakeAt.Count > 0) return;
        fakeFn = FakePad; int target = Marshal.GetFunctionPointerForDelegate(fakeFn).ToInt32();
        foreach (ProcessModule pm in Process.GetCurrentProcess().Modules)
        {
            if (!pm.ModuleName.ToLower().StartsWith("xinput")) continue;
            IntPtr fn = GetProcAddress(pm.BaseAddress, "XInputGetState");
            if (fn == IntPtr.Zero || fakeAt.Contains(fn)) continue;
            byte[] old = new byte[5]; Marshal.Copy(fn, old, 0, 5);
            uint prot; VirtualProtect(fn, (UIntPtr)5u, 0x40, out prot);
            Marshal.WriteByte(fn, 0, 0xE9); Marshal.WriteInt32(fn, 1, target - (fn.ToInt32() + 5));
            VirtualProtect(fn, (UIntPtr)5u, prot, out prot);
            fakeAt.Add(fn); fakeOld.Add(old); Log("test controller in " + pm.ModuleName);
        }
        if (fakeAt.Count == 0) Log("test controller: no xinput module loaded");
    }
    void FakePadOff()
    {
        for (int i = fakeAt.Count - 1; i >= 0; i--)
        {
            uint prot; VirtualProtect(fakeAt[i], (UIntPtr)5u, 0x40, out prot); Marshal.Copy(fakeOld[i], 0, fakeAt[i], 5); VirtualProtect(fakeAt[i], (UIntPtr)5u, prot, out prot);
        }
        if (fakeAt.Count > 0) Log("test controller off"); fakeAt.Clear(); fakeOld.Clear();
    }
    readonly uint myPid = (uint)Process.GetCurrentProcess().Id; bool padBroken;

    public Gunplay()
    {
        gameDir = AppDomain.CurrentDomain.BaseDirectory;
        logFile = Path.Combine(gameDir, "scripts\\Gunplay.log");
        try { if (File.Exists(logFile)) File.Delete(logFile); } catch { }
        LoadIni();
        LoadState();
        test = File.Exists(Path.Combine(gameDir, "gunplay_test.txt"));
        Interval = 0;
        Tick += new EventHandler(OnTick);
        Log("started" + (test ? " (test file present)" : "") + ", language " + Lang);
    }

    void Log(string s) { try { File.AppendAllText(logFile, DateTime.Now.ToString("HH:mm:ss.fff ") + s + "\r\n"); } catch { } }
    int trace;          // test: log every stage of the next <trace> frames
    void St(string s) { stage = s; if (trace > 0) Log("  @" + frame + " " + s); }
    int fgFrame = -1; bool fgVal;
    bool Fg() { if (fgFrame != frame) { fgFrame = frame; fgVal = false; try { uint pid; GetWindowThreadProcessId(GetForegroundWindow(), out pid); fgVal = pid == myPid; } catch { } } return fgVal; }
    bool KeyHeld(int vk) { return vk != 0 && Fg() && (GetAsyncKeyState(vk) & 0x8000) != 0; }

    static string F(float v) { return v.ToString("0.###", CultureInfo.InvariantCulture); }

    void LoadIni()
    {
        string p = Path.Combine(gameDir, "scripts\\Gunplay.ini");
        if (!File.Exists(p)) return;
        try
        {
            foreach (string raw in File.ReadAllLines(p))
            {
                string ln = raw; int c = ln.IndexOf(';'); if (c >= 0) ln = ln.Substring(0, c);
                int eq = ln.IndexOf('='); if (eq < 1) continue;
                string k = ln.Substring(0, eq).Trim().ToLowerInvariant(), v = ln.Substring(eq + 1).Trim();
                float f; bool hasF = float.TryParse(v, NumberStyles.Float, CultureInfo.InvariantCulture, out f);
                int iv = 0; bool hasI = v.StartsWith("0x") ? int.TryParse(v.Substring(2), NumberStyles.HexNumber, CultureInfo.InvariantCulture, out iv) : int.TryParse(v, out iv);
                bool b = v == "1" || v.ToLowerInvariant() == "true";
                switch (k)
                {
                    case "language": { string lv = v.ToLowerInvariant(); Lang = lv.StartsWith("en") ? "en" : (lv.IndexOf("plain") >= 0 || lv == "vi0") ? "plain" : "vi"; } break;
                    case "vifont": if (hasI) ViFont = iv; break; case "wheeltext": if (hasF) WheelText = f; break; case "wheeltextup": if (hasF) WheelTextUp = f; break;
                    case "camera": EnableCamera = b; break;
                    case "reticle": EnableReticle = b; break;
                    case "bars": EnableBars = b; break;
                    case "focus": EnableFocus = b; break;
                    case "vitals": EnableVitals = b; break;
                    case "killcam": EnableKillCam = b; break;
                    case "vitalshots": VitalShots = b; break;
                    case "enemylight": EnemyLight = b; break;
                    case "hitmarkers": HitMarkers = b; break;
                    case "shotkick": ShotKick = b; break;
                    case "keepbehind": if (hasF) KeepBehind = f; break;
                    case "aimdolly": if (hasF) AimDolly = f; break; case "rifledolly": if (hasF) RifleDolly = f; break; case "idledot": IdleDot = b; break; case "drivebyup": if (hasF) DriveByUp = f; break; case "shouldermirror": mirMode = b ? 1 : 0; break; case "lockon": LockOn = b; break;
                    case "focusdolly": if (hasF) FocusDolly = f; break;
                    case "aimfov": if (hasF) AimFov = f; break;
                    case "focusfov": if (hasF) FocusFov = f; break;
                    case "focusspeed": if (hasF) FocusScale = f; break;
                    case "focusseconds": if (hasF) FocusSeconds = f; break;
                    case "focusshotcost": if (hasF) FocusShotCost = f; break;
                    case "focusrefillseconds": if (hasF) FocusRefillSeconds = f; break;
                    case "focuskey": if (hasI) FocusKey = iv; break;
                    case "focuskey2": if (hasI) FocusKey2 = iv; break;
                    case "padfocus": if (hasI) PadFocus = iv; break;
                    case "killcamchance": if (hasF) KillCamChance = f; break;
                    case "killcamcooldown": if (hasF) KillCamCooldown = f; break;
                    case "killcamseconds": if (hasF) KillCamSeconds = f; break;
                    case "killcamspeed": if (hasF) KillCamScale = f; break;
                    case "reticlescale": if (hasF) ReticleScale = f; break;
                    case "wheel": EnableWheel = b || v == "2"; WheelForce = v == "2"; break;
                    case "items": EnableItems = b; break;
                    case "wheelkey": if (hasI) WheelKey = iv; break;
                    case "padwheel": if (hasI) PadWheel = iv; break;
                    case "wheelspeed": if (hasF) WheelScale = f; break;
                    case "wheelhold": if (hasF) WheelHold = f; break;
                    case "itemmax": if (hasI) ItemMax = iv; break;
                    case "tabkey": if (hasI) TabKey = iv; break;
                    case "padtab": if (hasI) PadTab = iv; break;
                    case "torchrange": if (hasF) TorchRange = f; break;
                    case "torchpower": if (hasF) TorchPower = f; break;
                }
            }
        }
        catch (Exception ex) { Log("ini: " + ex.Message); }
    }

    // ------------------------------------------------------------------ small maths
    static float Ease(float cur, float target, float rate, float dt) { return cur + (target - cur) * (1f - (float)Math.Exp(-rate * dt)); }
    static float Clamp01(float v) { return v < 0f ? 0f : (v > 1f ? 1f : v); }
    static float Smooth(float a, float b, float v) { float t = Clamp01((v - a) / (b - a)); return t * t * (3f - 2f * t); }
    static Vector3 V(float x, float y, float z) { return new Vector3(x, y, z); }
    static float Dot(Vector3 a, Vector3 b) { return a.X * b.X + a.Y * b.Y + a.Z * b.Z; }
    static float Len(Vector3 a) { return (float)Math.Sqrt(a.X * a.X + a.Y * a.Y + a.Z * a.Z); }
    static Vector3 Sub(Vector3 a, Vector3 b) { return new Vector3(a.X - b.X, a.Y - b.Y, a.Z - b.Z); }
    static Vector3 Add(Vector3 a, Vector3 b, float k) { return new Vector3(a.X + b.X * k, a.Y + b.Y * k, a.Z + b.Z * k); }
    static Vector3 Cross(Vector3 a, Vector3 b) { return new Vector3(a.Y * b.Z - a.Z * b.Y, a.Z * b.X - a.X * b.Z, a.X * b.Y - a.Y * b.X); }
    static Vector3 Norm(Vector3 a) { float l = Len(a); return l < 1e-6f ? new Vector3(0f, 0f, 0f) : new Vector3(a.X / l, a.Y / l, a.Z / l); }

    void SetView(Vector3 pos, Vector3 dir, float fov)
    {
        viewPos = pos; viewDir = dir; viewFov = fov;
        Vector3 r = Norm(new Vector3(dir.Y, -dir.X, 0f));
        if (Len(r) < 0.5f) r = new Vector3(1f, 0f, 0f);
        viewRight = r; viewUp = Cross(r, dir);
    }

    // world point -> screen fractions; size1m = how tall one metre is at that depth (fraction of the screen height)
    bool Project(Vector3 p, out float sx, out float sy, out float size1m)
    {
        Vector3 d = Sub(p, viewPos); float depth = Dot(d, viewDir);
        sx = sy = size1m = 0f;
        if (depth < 0.35f) return false;
        float th = (float)Math.Tan(viewFov * Math.PI / 360.0);
        sx = 0.5f + 0.5f * Dot(d, viewRight) / (depth * th * aspect);
        sy = 0.5f - 0.5f * Dot(d, viewUp) / (depth * th);
        size1m = 0.5f / (depth * th);
        return sx > -0.05f && sx < 1.05f && sy > -0.05f && sy < 1.05f;
    }

    // ------------------------------------------------------------------ drawing
    double texRetryAt;
    bool Textures()
    {
        if (texTried && txd > 0 && tDot > 0) return true;
        if (texTried && now < texRetryAt) return false;      // not there (yet): try again every 2 s instead of giving up for good
        texTried = true; texRetryAt = now + 2.0;
        try
        {
            if (txd <= 0) txd = Function.Call<int>("LOAD_TXD", "gunplay");      // once per world (a retry only asks again for the pictures)
            tDot = Tex("gp_dot"); tRing = Tex("gp_ring"); tBrk = Tex("gp_brk"); tCross = Tex("gp_cross");
            tGlow = Tex("gp_glow"); tVig = Tex("gp_vig"); tHeart = Tex("gp_heart"); tEye = Tex("gp_eye");
            tGrad = Tex("gp_grad"); tCircle = Tex("gp_circle"); tRing2 = Tex("gp_ring2"); tBrk2 = Tex("gp_brk2"); tRing3 = Tex("gp_ring3"); tRing4 = Tex("gp_ring4"); tArcL = Tex("gp_arcl"); tArcR = Tex("gp_arcr"); tCross2 = Tex("gp_cross2");
            Log("LOAD_TXD gunplay = " + txd + " textures " + tDot + " " + tRing + " " + tBrk + " " + tCross + " " + tGlow + " " + tVig + " " + tHeart + " " + tEye);
        }
        catch (Exception ex) { Log("textures: " + ex.Message); }
        bool good = txd > 0 && tDot > 0;
        if (!good && ++texFails == 3 && !texWarned)
        {
            // Nexus report (1.2): "none of the textures show up in-game" - say so on screen once instead of a silent HUD
            texWarned = true;
            Log("gunplay.wtd did not load (3 tries): FusionFix's update folder is not being read, or every texture slot is taken");
            try { Function.Call("PRINT_STRING_WITH_LITERAL_STRING_NOW", "STRING", Lang != "en" ? Gx("Gunplay: kh\u00f4ng t\u1ea3i \u0111\u01b0\u1ee3c h\u00ecnh \u1ea3nh (gunplay.wtd). Xem README, m\u1ee5c TROUBLESHOOTING.") : "Gunplay: its pictures (gunplay.wtd) did not load. See Gunplay's README, TROUBLESHOOTING.", 10000, 1); } catch { }
        }
        if (good && texFails > 0) { Log("textures loaded after " + texFails + " failed tries"); texFails = 0; }
        return good;
    }
    int texFails; bool texWarned;
    int Tex(string n) { return Function.Call<int>("GET_TEXTURE", txd, n); }

    // the ped's address in memory (the shoulder mirror and the per-ped bookkeeping). Priler's ScriptHookDotNet 1.7.1.9 has a
    // public Ped.MemoryAddress; the public 1.7.1.8 keeps the same property internal, so a plain "p.MemoryAddress" did not
    // build there at all (Nexus: "'GTA.Ped' does not contain a definition for 'MemoryAddress'"). Read through reflection
    // it works on both.
    static System.Reflection.PropertyInfo pedAddrProp; static bool pedAddrTried;
    int PedAddr(Ped p)
    {
        if (p == null) return 0;
        if (!pedAddrTried)
        {
            pedAddrTried = true;
            try { pedAddrProp = typeof(Ped).GetProperty("MemoryAddress", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.NonPublic); } catch (Exception ex) { Log("ped address: " + ex.Message); }
            Log("ped address: " + (pedAddrProp == null ? "not available (shoulder mirror off)" : pedAddrProp.GetGetMethod() != null ? "public" : "internal, read through reflection"));
        }
        if (pedAddrProp == null) return 0;
        try { return (int)pedAddrProp.GetValue(p, null); } catch { return 0; }
    }

    // another weapon wheel mod on the same buttons (Nexus: Simple Weapon and Radio Wheel = IV_Weapon_Wheel.asi, Tab / LB):
    // both wheels opened at once and fought over the pick, so neither took the weapon. Gunplay's wheel steps aside and says
    // so once; Wheel = 2 in Gunplay.ini keeps it anyway.
    bool otherWheelChecked;
    [DllImport("kernel32.dll", CharSet = CharSet.Ansi)] static extern IntPtr GetModuleHandleA(string name);
    void CheckOtherWheel()
    {
        otherWheelChecked = true;
        bool other = false; try { other = GetModuleHandleA("IV_Weapon_Wheel.asi") != IntPtr.Zero; } catch { }
        if (!other) return;
        Log("IV_Weapon_Wheel.asi (Simple Weapon and Radio Wheel) is loaded" + (EnableWheel && !WheelForce ? ": Gunplay's wheel steps aside (Wheel = 2 keeps it)" : ""));
        if (!EnableWheel || WheelForce) return;
        EnableWheel = false; otherWheelNote = true;      // (said the first time the wheel button is pressed)
    }
    bool otherWheelNote;
    void OtherWheelNote()
    {
        bool fg = false; try { uint pid; GetWindowThreadProcessId(GetForegroundWindow(), out pid); fg = pid == myPid; } catch { }
        bool press = (fg && WheelKey != 0 && (GetAsyncKeyState(WheelKey) & 0x8000) != 0) || (padOk && PadWheel != 0 && (pad.buttons & PadWheel) != 0);
        if (!press) return;
        otherWheelNote = false; Log("wheel button pressed: the other wheel mod has it (notice shown)");
        try { Function.Call("PRINT_STRING_WITH_LITERAL_STRING_NOW", "STRING", Lang != "en" ? Gx("Gunplay: \u0111\u00e3 c\u00e0i Simple Weapon and Radio Wheel n\u00ean d\u00f9ng b\u00e1nh xe v\u0169 kh\u00ed c\u1ee7a n\u00f3. \u0110\u1ec3 d\u00f9ng b\u00e1nh xe c\u1ee7a Gunplay: x\u00f3a IV_Weapon_Wheel.asi ho\u1eb7c \u0111\u1eb7t Wheel = 2 trong Gunplay.ini.") : "Gunplay: Simple Weapon and Radio Wheel is installed, so its weapon wheel is used. For Gunplay's wheel remove IV_Weapon_Wheel.asi, or set Wheel = 2 in Gunplay.ini.", 9000, 1); } catch { }
    }

    // square sprite: centre (fractions), height as a fraction of the screen height
    void Spr(int t, float cx, float cy, float h, int r, int g, int b, int a)
    {
        if (t <= 0 || a <= 0) return;
        Function.Call("DRAW_SPRITE", t, cx, cy, h / aspect, h, 0.0f, r, g, b, a > 255 ? 255 : a);
    }
    void Rect(float x, float y, float w, float h, int r, int g, int b, int a)
    {
        if (a <= 0 || w <= 0f) return;
        Function.Call("DRAW_RECT", x + w / 2f, y + h / 2f, w, h, r, g, b, a > 255 ? 255 : a);
    }

    // ------------------------------------------------------------------ frame
    void OnTick(object s, EventArgs e)
    {
        try { Frame(); }
        catch (Exception ex) { if (errs++ < 25) Log("ERR at '" + stage + "' " + ex); try { Release(); } catch { } }
    }

    // The Complete Edition switches episodes (and loads saves) inside one session: the game then throws away the script
    // cameras and texture dictionaries it gave us, and the old camera number can come back as the GAME's own camera
    // (Nexus report, 1.2: "when u switch from episode to episode in the same gameplay session the script stops working").
    // Checked each time play resumes after a pause, a fade or a loading screen.
    double okSince = -1, offSince = -1; int lastEp = -2, lastTimer = -1;
    void CheckReload(double offFor)
    {
        int ep = Episode(), tm = -1;
        try { Pointer pt = typeof(int); Function.Call("GET_GAME_TIMER", pt); tm = (int)pt; } catch { }
        bool fresh = lastEp != -2 && ep != lastEp;
        bool reset = lastTimer > 0 && tm >= 0 && tm < lastTimer - 1000;      // the game's clock went back: a new session
        bool camGone = false;
        try { camGone = (aimCam != 0 && !Function.Call<bool>("DOES_CAM_EXIST", aimCam)) || (killCam != 0 && !Function.Call<bool>("DOES_CAM_EXIST", killCam)); } catch { }
        if (fresh || reset || camGone || offFor > 3.0)
            Log("resume after " + F((float)offFor) + " s: episode " + lastEp + " -> " + ep + ", game timer " + lastTimer + " -> " + tm + ", cams game " + CamHandle("GET_GAME_CAM") + " root " + CamHandle("GET_ROOT_CAM") + " mine " + aimCam + "/" + killCam + (camGone ? " (gone)" : "") + ", txd " + txd);
        lastEp = ep; if (tm >= 0) lastTimer = tm;
        if (fresh || reset || camGone) StartFresh(fresh ? "episode changed" : reset ? "game reloaded" : "camera gone");
    }
    void StartFresh(string why)
    {
        Log("start fresh: " + why);
        // nothing of the old world is ours any more: forget it without touching it (the numbers may be someone else's now)
        aimCamOn = false; aimCam = 0; kcOn = false; kcSetInv = false; killCam = 0; kcVictim = null;
        if (wheelOn || wheelCamOff) { wheelOn = false; wheelCamOff = false; for (int i = 0; i < 8; i++) wTex[i] = 0; for (int i = 0; i < 6; i++) iTex[i] = 0; }
        live.Clear(); pending.Clear();
        lastClip = -1; lastWeapon = -1; lastHealth = -1; glovesApplied = false;
        texTried = false; txd = -1; texRetryAt = 0;
        Release();
    }

    void Release()          // hand everything back to the game
    {
        if (aimCamOn) { try { CamOff(aimCam); } catch { } aimCamOn = false; }
        if (kcOn) EndKillCam();
        if (dbg && (focus || wheelOn || timeScale != 1f)) Log("release: focus " + focus + " wheel " + wheelOn + " speed " + F(timeScale));  if (wheelOn || wheelCamOff) { try { CloseWheel(null, false); } catch { } }
        wheelT = 0f; wkDownAt = -1;
        focus = false; aimT = 0f; focusT = 0f; dolly = 0f; zoom = 1f;
        if (timeScale != 1f) { timeScale = 1f; Function.Call("SET_TIME_SCALE", 1.0f); }
    }

    // ------------------------------------------------------------------ cameras (the game's own functions; the script
    // API's Game.DefaultCamera is null while the game is in its aim camera)
    int CamHandle(string native) { Pointer p = typeof(int); Function.Call(native, p); return (int)p; }
    bool ReadCam(int c, out Vector3 pos, out Vector3 rot, out float fov)
    {
        pos = new Vector3(0f, 0f, 0f); rot = pos; fov = 0f;
        if (c == 0 || !Function.Call<bool>("DOES_CAM_EXIST", c)) return false;
        Pointer x = typeof(float), y = typeof(float), z = typeof(float);
        Function.Call("GET_CAM_POS", c, x, y, z); pos = new Vector3((float)x, (float)y, (float)z);
        Pointer rx = typeof(float), ry = typeof(float), rz = typeof(float);
        Function.Call("GET_CAM_ROT", c, rx, ry, rz); rot = new Vector3((float)rx, (float)ry, (float)rz);
        Pointer f = typeof(float); Function.Call("GET_CAM_FOV", c, f); fov = (float)f;
        return fov > 1f && (pos.X != 0f || pos.Y != 0f);
    }
    static Vector3 RotToDir(Vector3 rot)
    {
        double p = rot.X * Math.PI / 180.0, yw = rot.Z * Math.PI / 180.0;
        return new Vector3((float)(-Math.Sin(yw) * Math.Cos(p)), (float)(Math.Cos(yw) * Math.Cos(p)), (float)Math.Sin(p));
    }
    static Vector3 DirToRot(Vector3 d)
    {
        return new Vector3((float)(Math.Asin(Math.Max(-1.0, Math.Min(1.0, d.Z))) * 180.0 / Math.PI), 0f, (float)(Math.Atan2(-d.X, d.Y) * 180.0 / Math.PI));
    }
    bool ReadGameCam()
    {
        string[] src = { "GET_GAME_CAM", "GET_GAME_CAM_CHILD", "GET_ROOT_CAM" };
        Vector3 p, r; float f; bool got = false;
        for (int i = 0; i < src.Length; i++)
        {
            int c = CamHandle(src[i]);
            if (c != 0 && c == aimCam && !aimCamOn) { Log("camera " + c + " is the game's now: a new one for the aim view"); aimCam = 0; }
            if (c != 0 && c == killCam && !kcOn) { killCam = 0; }
            if (c == 0 || c == aimCam || c == killCam) continue;
            if (!ReadCam(c, out p, out r, out f)) continue;
            if (!got) { gamePos = p; gameRot = r; gameFov = f; gameDir2 = RotToDir(r); camSrc = i; got = true; if (!dbg) break; }
            if (dbg && now > nextCamLog) Log("  cam " + src[i] + " h " + c + " pos " + F(p.X) + "," + F(p.Y) + "," + F(p.Z) + " rot " + F(r.X) + "," + F(r.Z) + " fov " + F(f));
        }
        if (dbg && now > nextCamLog)
        {
            Log("  cams: game " + CamHandle("GET_GAME_CAM") + " child " + CamHandle("GET_GAME_CAM_CHILD") + " root " + CamHandle("GET_ROOT_CAM") + " mine " + aimCam + " used " + (got ? src[camSrc] : "none") + " aimT " + F(aimT));
            nextCamLog = now + 0.5;
        }
        return got;
    }
    double nextCamLog;
    int NewCam() { Pointer p = typeof(int); Function.Call("CREATE_CAM", 14, p); return (int)p; }
    void CamSet(int c, Vector3 pos, Vector3 rot, float fov)
    {
        Function.Call("SET_CAM_POS", c, pos.X, pos.Y, pos.Z); Function.Call("SET_CAM_ROT", c, rot.X, rot.Y, rot.Z); Function.Call("SET_CAM_FOV", c, fov);
    }
    void CamOn(int c) { Function.Call("SET_CAM_ACTIVE", c, true); Function.Call("SET_CAM_PROPAGATE", c, true); Function.Call("ACTIVATE_SCRIPTED_CAMS", true, true); }
    void CamOff(int c) { Function.Call("SET_CAM_ACTIVE", c, false); Function.Call("SET_CAM_PROPAGATE", c, false); Function.Call("ACTIVATE_SCRIPTED_CAMS", false, false); }

    void Frame()
    {
        now = sw.Elapsed.TotalSeconds; float dt = (float)Math.Min(0.1, now - last); last = now; frame++;
        if (trace > 0) trace--;
        St("test"); if (test) TestHook();
        St("player");
        Ped me = Player.Character;
        bool ok = me != null && me.Exists() && me.isAlive && Player.CanControlCharacter
                  && !Function.Call<bool>("IS_PAUSE_MENU_ACTIVE") && !Function.Call<bool>("IS_SCREEN_FADED_OUT");
        if (!ok) { Release(); barsT = 0f; if (okSince >= 0) { okSince = -1; offSince = now; } return; }
        if (okSince < 0) { okSince = now; CheckReload(now - offSince); }
        try { System.Drawing.Size rs = Game.Resolution; if (rs.Height > 0) { aspect = (float)rs.Width / rs.Height; resW = rs.Width; resH = rs.Height; } } catch { }
        myKey = PedAddr(me);
        if (!otherWheelChecked && frame > 60) CheckOtherWheel();

        // the controller's lock-on sends the shot to the game's own lock point, not to the reticle: off unless LockOn = 1
        if (now > nextLockSet) { nextLockSet = now + 1.0; try { Function.Call("DISABLE_PLAYER_LOCKON", Player, !LockOn); } catch (Exception ex) { if (!lockErr) { lockErr = true; Log("lock-on switch: " + ex.Message); } } }
        // --- weapon, aim, shots
        if (!glovesApplied && EnableItems && glovesWanted >= 0 && frame > 30) { glovesApplied = true; try { if (GloveCount(me) > glovesWanted && GloveOn(me) != (glovesWanted == 1)) Function.Call("SET_CHAR_COMPONENT_VARIATION", me, 4, glovesWanted, 0); } catch { } }
        St("weapon");
        int clip = 0, wtype = 0, kind = 0; style = 0;      // kind: 1 dot, 2 brackets, 3 scope; style: the reticle (1 handgun, 2 SMG, 3 rifle, 4 shotgun)
        try
        {
            GTA.value.Weapon w = me.Weapons.Current; wtype = (int)w.Type; WeaponSlot sl = w.Slot;
            style = sl == WeaponSlot.Handgun ? 1 : sl == WeaponSlot.SMG ? 2 : (sl == WeaponSlot.Rifle || sl == WeaponSlot.Heavy) ? 3 : sl == WeaponSlot.Shotgun ? 4 : 0; smg = sl == WeaponSlot.SMG; if (sl == WeaponSlot.Handgun || sl == WeaponSlot.SMG || sl == WeaponSlot.Rifle || sl == WeaponSlot.Heavy) kind = 1;
            else if (sl == WeaponSlot.Shotgun) kind = 2;
            else if (sl == WeaponSlot.Sniper) kind = 3;
            if (kind != 0) clip = w.AmmoInClip;
        }
        catch { kind = 0; }
        bool onFoot = !me.isInVehicle();
        padOk = false; if (!padBroken) { try { XState st0; if (PadRead(out st0)) { pad = st0.pad; padOk = true; } } catch { padBroken = true; } }   /* the script API's game keys are keyboard / mouse only: the triggers are read here */ bool aimKeyDown = Game.isGameKeyPressed(GameKey.Aim) || (padOk && pad.lt > 70), fireKeyDown = Game.isGameKeyPressed(GameKey.Attack) || (padOk && pad.rt > 70);
        bool gun = (kind == 1 || kind == 2) && onFoot && !me.isRagdoll && !me.isSwimming;
        if (testAim) aimKeyDown = true;
        bool aiming = gun && aimKeyDown;
        bool shot = kind != 0 && wtype == lastWeapon && lastClip >= 0 && clip < lastClip; if (onFoot != wasOnFoot) { shot = false; wasOnFoot = onFoot; }      /* getting into a car changes the clip count: not a shot */
        lastClip = clip; lastWeapon = wtype;
        St("gamecam");
        if (!ReadGameCam()) { if (aimCamOn) { CamOff(aimCam); aimCamOn = false; } return; }
        St("wheel");
        padOk = false;
        if (!padBroken) { try { XState st; if (PadRead(out st)) { pad = st.pad; padOk = true; } } catch { padBroken = true; } }
        if (dbg && frame % 240 == 1) Log("pad " + (padOk ? "connected, buttons " + pad.buttons.ToString("X4") + " lt " + pad.lt + " rt " + pad.rt + " rs " + pad.rx + "," + pad.ry : "not connected"));
        UpdateWheel(me, onFoot, wtype, dt); if (otherWheelNote) OtherWheelNote();

        St("scan"); ScanPeds(me);
        St("shot"); if (shot) OnShot(me);
        aimZone = Z_NONE; aimKey = 0;
        St("zone"); if (focus && !kcOn) aimZone = ZoneOnRay(gamePos, gameDir2, out aimKey);
        St("hits"); WatchHits(me); CheckPending(me);

        // --- Focus
        St("focus");
        focusPadPress = false; bool fk = FocusInput();
        if (EnableFocus && fk && !fkPrev && !wheelOn)
        {
            toggleByPad = focusPadPress;      // (the pad's Focus button is also the game's zoom click; a key is not)
            if (focus) EndFocus();
            else if (aiming && meter > 0.06f && !kcOn) { focus = true; focusAimLost = -1; focusOnAt = now; focusToggleAt = now; Log("focus on, meter " + F(meter)); }
        }
        fkPrev = fk;
        if (focus)
        {
            meter -= dt / FocusSeconds; if (shot) meter -= FocusShotCost;
            if (!aiming) { if (focusAimLost < 0) focusAimLost = now; if (now - focusAimLost > 0.6) EndFocus(); } else focusAimLost = -1;
            if (meter <= 0f) { meter = 0f; emptyFlash = now; EndFocus(); }
        }
        else if (now > focusCooldown && meter < 1f) meter = Math.Min(1f, meter + dt / FocusRefillSeconds);
        aimT = Ease(aimT, aiming ? 1f : 0f, 9f, dt);
        focusT = Ease(focusT, focus ? 1f : 0f, 8f, dt);
        if (shot) { punch = 1f; lastShot = now; }
        punch = Ease(punch, 0f, 14f, dt);
        if (shot) bloom = Math.Min(style == 3 ? 2f : style == 4 ? 1.6f : 1.35f, bloom + (style == 3 ? 0.7f : style == 2 ? 0.45f : 1f)); if (now - lastShot > (style >= 3 ? 0.10 : 0.06)) bloom = Ease(bloom, 0f, style == 3 ? 3f : style == 4 ? 4.5f : 8f, dt);      /* builds up over a burst */ float spd = 0f; try { spd = Len(me.Velocity); } catch { } moveT = Ease(moveT, Clamp01(spd / 1.6f), 7f, dt);      /* and the reticle opens as he moves */
        onPed = gun && aimKeyDown && AimOnPed(); if (onPed && !onPedPrev) onPedAt = now; onPedPrev = onPed; ringT = Ease(ringT, onPed ? 1f : 0f, 14f, dt); ducking = false; try { ducking = Function.Call<bool>("IS_CHAR_DUCKING", me); } catch { } if (dbg && shot) Log("ret shot bloom " + F(bloom) + " kind " + kind); if (dbg && frame % 20 == 0 && aimKeyDown) { bool lk = false; try { lk = Function.Call<bool>("IS_PLAYER_TARGETTING_ANYTHING", Player); } catch { } Log("ret onPed " + onPed + " ringT " + F(ringT) + " bloom " + F(bloom) + " move " + F(moveT) + " duck " + ducking + " lock " + lk + " style " + style); }

        // --- kill camera, game speed, cameras
        St("camera");
        if (kcOn) UpdateKillCam(me, dt); else UpdateAimCamera(me, dt); UpdateMirror(me, onFoot);
        St("speed");
        float want = kcOn ? KillCamScale : (wheelOn ? WheelScale : (focus ? FocusScale : 1f));
        if (Math.Abs(want - timeScale) > 0.002f || want != 1f)
        {
            float rate = kcOn || wheelOn || wheelT > 0.05f ? 16f : (want < timeScale ? 9f : 5f);      // into Focus quickly, out of it gently
            timeScale = Math.Abs(want - timeScale) < 0.01f ? want : Ease(timeScale, want, rate, dt);
            Function.Call("SET_TIME_SCALE", timeScale);
        }
        else if (timeScale != 1f) { timeScale = 1f; Function.Call("SET_TIME_SCALE", 1.0f); }

        // --- health bookkeeping for the bars
        St("bars");
        if (now > nextSaveCheck) { nextSaveCheck = now + 1.0; CheckRestock(); }
        int hp = 200; try { Pointer ph = typeof(int); Function.Call("GET_CHAR_HEALTH", me, ph); hp = (int)ph; } catch { }
        if (lastHealth >= 0 && hp < lastHealth) lastHealthDrop = now;
        lastHealth = hp;
        if (aiming || focus || wheelOn || now - lastShot < 3.0 || now - lastHealthDrop < 4.0 || now - emptyFlash < 1.0) showBarsUntil = now + 2.0;
        wheelT = Ease(wheelT, wheelOn ? 1f : 0f, 16f, dt);
        barsT = Ease(barsT, now < showBarsUntil ? 1f : 0f, 7f, dt);

        // --- draw
        St("draw");
        if (!Textures()) return;
        if (EnableReticle) { try { AppDomain.CurrentDomain.SetData("Gunplay.Ret", Environment.TickCount); } catch { } }      // VI HUD: Gunplay draws the reticles, no second dot
        // one (invisible) sprite every frame: under the RTX mod a script that drew and then draws nothing can stall
        Function.Call("SET_TEXT_RENDER_ID", 8);      /* the display: another script (the phone) can leave drawing pointed at its own screen */ Function.Call("DRAW_SPRITE", tDot, 0.0005f, 0.0005f, 0.0004f, 0.0004f, 0.0f, 0, 0, 0, 1);
        if (torchOn && onFoot) DrawTorch(me);
        if (kcOn)
        {
            // (HIDE_HUD_AND_RADAR_THIS_FRAME would hide these sprites too: the vignette's dark corners cover the HUD instead)
            Rect(0f, 0f, 1f, 1f, 6, 4, 10, 46);
            Spr2(tVig, 0.5f, 0.5f, 1.06f, 1.06f, 0, 0, 0, 245); if (HitMarkers) DrawHitMarker();
            return;
        }
        if (focusT > 0.01f)
        {
            // a dark, cool grade in IV's own palette; the vignette closes in as Focus starts, with one bright pulse
            float since = (float)(now - focusOnAt), open = focus ? 1f - Smooth(0f, 0.45f, since) : 0f;
            Rect(0f, 0f, 1f, 1f, 16, 18, 24, (int)(84 * focusT));
            float vs = 1.04f + 0.34f * open;
            Spr2(tVig, 0.5f, 0.5f, vs, vs, 3, 4, 7, (int)(196 * focusT));
            if (focus && since < 0.30f) { float p = 1f - since / 0.30f; Rect(0f, 0f, 1f, 1f, 225, 225, 225, (int)(28 * p * p)); }
            if (EnableVitals) DrawVitals(me);
        }
        if (EnableBars && barsT > 0.01f && !Function.Call<bool>("IS_HELP_MESSAGE_BEING_DISPLAYED")) DrawBars(me, hp);
        if (wheelT > 0.01f) { DrawWheel(me, hp); return; }
        if (fontPage) { DrawFontPage(); return; }
        if (glyphFont >= 0) { DrawGlyphPage(); return; }
        if (iconPage > 0) { DrawIconPage(); return; }
        bool showRet = EnableReticle && gun && (aimKeyDown || fireKeyDown || now - lastShot < 0.6 || aimT > 0.02f);
        // drive-bys: the game's own reticle is blanked there too, so the dot stands in while he shoots from a vehicle
        bool dbAim = !onFoot && ((padOk && (pad.buttons & 0x0100) != 0) || Game.isGameKeyPressed(GameKey.Aim)); CheckHud();
        bool driveBy = EnableReticle && !onFoot && kind == 1 && (dbAim || Game.isGameKeyPressed(GameKey.Attack) || now - lastShot < 1.5); retUp = driveBy ? DriveByUp * 1080f : 0f;      // (the triggers drive the car)
        if (hudOff) { } else if (showRet || driveBy) DrawReticle(driveBy ? 2 : style, driveBy); else if (EnableReticle && IdleDot && gun) Spr(tDot, 0.5f, 0.5f, 0.0112f * ReticleScale, 255, 255, 255, 190);
        if (HitMarkers && !hudOff) DrawHitMarker(); retUp = 0f;
        if (dbg && dbgDraw) DrawDebug(me);
    }

    void Spr2(int t, float cx, float cy, float w, float h, int r, int g, int b, int a)
    {
        if (t <= 0 || a <= 0) return;
        Function.Call("DRAW_SPRITE", t, cx, cy, w, h, 0.0f, r, g, b, a > 255 ? 255 : a);
    }

    bool FocusInput()
    {
        bool fg = false;
        try { uint pid; GetWindowThreadProcessId(GetForegroundWindow(), out pid); fg = pid == myPid; } catch { }
        if (!fg) return false;
        if (FocusKey != 0 && (GetAsyncKeyState(FocusKey) & 0x8000) != 0) return true;
        if (FocusKey2 != 0 && (GetAsyncKeyState(FocusKey2) & 0x8000) != 0) return true;
        bool byPad = PadFocus != 0 && padOk && (pad.buttons & PadFocus) != 0;
        if (byPad) focusPadPress = true;
        return byPad;
    }

    void EndFocus()
    {
        if (!focus) return;
        focus = false; focusCooldown = now + 1.5; focusToggleAt = now; Log("focus off, meter " + F(meter));
    }

    // ------------------------------------------------------------------ aim camera
    void UpdateAimCamera(Ped me, float dt)
    {
        // the player's own aim zoom (mouse wheel / right-stick click) is followed. Only when Focus was switched with the pad
        // (its Focus button is also the game's zoom click) does the field of view stay where it was, around the toggle and
        // during Focus. Switched with the key, the mouse wheel zooms in Focus too (Nexus: "when using Dead-Eye it should be
        // possible to zoom in using the mouse wheel")
        bool holdZoom = toggleByPad && (focus || now - focusToggleAt < 0.8);
        if (aimT < 0.05f) aimBaseFov = 0f; else if (aimBaseFov < 1f || !holdZoom) aimBaseFov = gameFov;
        float gfov = aimT > 0.3f && aimBaseFov > 1f ? aimBaseFov : gameFov;
        Vector3 head = me.GetBonePosition(Bone.Head);
        Vector3 h = Sub(head, gamePos); float along = Dot(h, gameDir2);
        float lateral = Len(Sub(h, new Vector3(gameDir2.X * along, gameDir2.Y * along, gameDir2.Z * along))); camSide = Dot(h, new Vector3(gameDir2.Y, -gameDir2.X, 0f));      /* + = the camera is over his left shoulder */
        // the game's own aim camera sits about 0.7 m behind his head; while it is still the follow camera (4 m back, the
        // first moments of an aim, or aim held while he cannot aim) nothing is changed
        if (swapHold)
        {
            // a weapon change restarted the aim: hold the view until the game's camera is back over the shoulder
            double st = now - swapAt; bool back = along < 1.2f && lateral > 0.38f;
            if (!back) swapLeft = true;
            if (dbg) Log("swap hold " + F((float)st) + " along " + F(along) + " lateral " + F(lateral) + " side " + F(camSide));
            if (aimT < 0.5f || st > 1.2 || (back && (swapLeft || st > 0.3))) { swapHold = false; if (dbg) Log("swap hold end " + F((float)st)); }
            else
            {
                if (aimCam == 0 || !Function.Call<bool>("DOES_CAM_EXIST", aimCam)) aimCam = NewCam();
                CamSet(aimCam, holdPos, holdRot, holdFov);
                if (!aimCamOn) { CamOn(aimCam); aimCamOn = true; }
                SetView(holdPos, holdDir, holdFov);
                return;
            }
        }
        float baseDolly = style == 3 ? RifleDolly : AimDolly; if (aimT < 0.05f || along > 2.0f) aimSide = false; float want = baseDolly + (FocusDolly - baseDolly) * focusT, dTarget = 0f;
        if (EnableCamera && aimT > 0.001f)
        {
            if (want < 0f)
            {
                // moving back: as the game's camera comes in from the follow view it is simply stopped at the looser
                // distance (and let go the same way on the way out), so there is no tight frame first; never into a building
                float safe = SafeBack(head, -want, along, dt);
                if (lateral > 0.38f && along < 1.2f) aimSide = true;      /* once it is the aim camera it stays so: the shoulder swap carries it across behind his head */ dTarget = -Math.Max(0f, Math.Min(safe, AimCamBehind + safe - along)) * (aimSide ? 1f : Smooth(0.26f, 0.38f, lateral));
            }
            else if (want > 0f) dTarget = aimT * (1f - Smooth(0.95f, 1.7f, along)) * Math.Min(want, Math.Max(0f, along - KeepBehind));   // moving in: stay behind his head
        }
        float inAim = aimT * (1f - Smooth(2.0f, 4.0f, along));
        float zTarget = EnableCamera ? 1f + inAim * ((AimFov - 1f) + (FocusFov - AimFov) * focusT) : 1f;
        dolly = Ease(dolly, dTarget, 30f, dt);
        zoom = Ease(zoom, zTarget, 9f, dt);
        bool camWanted = Math.Abs(dolly) > 0.004f || Math.Abs(zoom - 1f) > 0.003f;      // (a shot alone never switches it on)
        float kick = ShotKick && camWanted ? punch : 0f;
        float fov = gfov * zoom * (1f + kick * 0.022f);
        if (camWanted)
        {
            if (aimCam == 0 || !Function.Call<bool>("DOES_CAM_EXIST", aimCam)) aimCam = NewCam();
            Vector3 pos = Add(gamePos, gameDir2, dolly - kick * 0.02f);
            CamSet(aimCam, pos, gameRot, fov);
            if (!aimCamOn) { CamOn(aimCam); aimCamOn = true; }
            SetView(pos, gameDir2, fov);
            holdPos = pos; holdFov = fov;
        }
        else
        {
            if (aimCamOn) { CamOff(aimCam); aimCamOn = false; }
            SetView(gamePos, gameDir2, gfov);
            holdPos = gamePos; holdFov = gfov;
        }
        if (camLog && aimT > 0.05f) Log("camf game " + F(gameFov) + " used " + F(aimCamOn ? fov : gfov) + " on " + (aimCamOn ? 1 : 0) + " dolly " + F(dolly) + " punch " + F(punch) + " along " + F(along) + " base " + F(aimBaseFov));
        {
        }
        holdDir = gameDir2; holdRot = gameRot;
        if (mcam)
        {
            float hd = me.Heading * (float)Math.PI / 180f; Vector3 rr = new Vector3((float)Math.Cos(hd), (float)Math.Sin(hd), 0f);
            float dd = 2f * Dot(Sub(holdPos, head), rr);
            Vector3 mp = new Vector3(holdPos.X - dd * rr.X, holdPos.Y - dd * rr.Y, holdPos.Z - dd * rr.Z);
            if (aimCam == 0 || !Function.Call<bool>("DOES_CAM_EXIST", aimCam)) aimCam = NewCam();
            CamSet(aimCam, mp, new Vector3(gameRot.X, -gameRot.Y, 2f * me.Heading - gameRot.Z), holdFov);
            if (!aimCamOn) { CamOn(aimCam); aimCamOn = true; }
        }
        if (dbg && now > nextDbgLog && aimT > 0.5f)
        {
            nextDbgLog = now + 0.5;
            Log("cam along " + F(along) + " lateral " + F(lateral) + " gfov " + F(gfov) + " dolly " + F(dolly) + " backOk " + F(backOk) + " zoom " + F(zoom) + " src " + camSrc + " rot " + F(gameRot.X) + "," + F(gameRot.Y) + "," + F(gameRot.Z) + " headZ-camZ " + F(head.Z - gamePos.Z) + " side " + F(Dot(h, new Vector3(gameDir2.Y, -gameDir2.X, 0f))));
        }
    }

    // Is there open sky over this point, and ground under it? One probe straight down from 25 m above: under a roof (or
    // inside a building's shell) it stops above the point.
    bool OpenAbove(Vector3 p)
    {
        Pointer gz = typeof(float);
        bool found = Function.Call<bool>("GET_GROUND_Z_FOR_3D_COORD", p.X, p.Y, p.Z + 25f, gz);
        return !found || (float)gz < p.Z - 0.25f;
    }

    // How far the camera may back away along the aim ray. The script has no way to ask the game about walls, so it
    // backs away only under open sky and only as far as every point on the way is under open sky too; indoors, under
    // bridges and against a facade the camera stays where the game put it.
    float SafeBack(Vector3 head, float want, float along, float dt)
    {
        float ok = 0f;
        if (along > 0.55f && OpenAbove(head))                    // (along < 0.55: the game already pulled its camera in)
        {
            for (float t = 0.15f; t <= want + 0.14f; t += 0.15f)
            {
                if (!OpenAbove(Add(gamePos, gameDir2, -(t + 0.15f)))) break;      // keep 0.15 m of air behind the camera
                ok = Math.Min(want, t);
            }
        }
        backOk = ok < backOk ? Ease(backOk, ok, 18f, dt) : Ease(backOk, ok, 5f, dt);   // give way fast, return slowly
        return Math.Min(want, backOk);
    }

    // ------------------------------------------------------------------ people around
    void ScanPeds(Ped me)
    {
        if (now < nextScan) return;
        nextScan = now + 0.15;
        Vector3 mp = me.Position;
        Ped[] ps = World.GetPeds(mp, 60f);
        live.Clear();
        foreach (Ped p in ps)
        {
            if (p == null || !p.Exists()) continue;
            int k = PedAddr(p); if (k == 0) k = p.GetHashCode(); if ((myKey != 0 && k == myKey) || p == me) continue;
            Trk t;
            if (!trk.TryGetValue(k, out t))
            {
                t = new Trk(); t.ped = p; t.key = k; t.dead = p.isDead; trk[k] = t;
                try { t.cop = p.PedType == PedType.Cop; } catch { }
                try { t.mission = p.isRequiredForMission; } catch { }
            }
            t.ped = p; t.seen = now; t.dist = Len(Sub(p.Position, mp));
            if (!t.dead && !p.isDead)          // (a dying man has already dropped his gun: keep what he was while alive)
            {
                bool armed = false;
                try { WeaponSlot s = p.Weapons.Current.Slot; armed = s == WeaponSlot.Handgun || s == WeaponSlot.Shotgun || s == WeaponSlot.SMG || s == WeaponSlot.Rifle || s == WeaponSlot.Sniper || s == WeaponSlot.Heavy; } catch { }
                t.armed = armed; if (armed) t.armedSeen = now;
                bool combat = false; try { combat = p.isInCombat; } catch { }
                t.hostile = armed || combat;
            }
            live.Add(t);
        }
        if (frame % 64 == 0)
        {
            List<int> old = null;
            foreach (KeyValuePair<int, Trk> kv in trk) if (now - kv.Value.seen > 6.0) { if (old == null) old = new List<int>(); old.Add(kv.Key); }
            if (old != null) foreach (int k in old) trk.Remove(k);
        }
    }

    // the vitals of one person: where a shot counts as what, and how big each zone is (metres)
    static readonly Bone[] VB = { Bone.Head, Bone.Spine3, Bone.LeftHand, Bone.RightHand, Bone.LeftForearm, Bone.RightForearm, Bone.LeftCalf, Bone.RightCalf, Bone.LeftFoot, Bone.RightFoot };
    static readonly int[] VZ = { Z_KILL, Z_KILL, Z_ARM, Z_ARM, Z_ARM, Z_ARM, Z_LEG, Z_LEG, Z_LEG, Z_LEG };
    static readonly float[] VR = { 0.15f, 0.13f, 0.10f, 0.10f, 0.09f, 0.09f, 0.12f, 0.12f, 0.10f, 0.10f };
    static readonly bool[] VDraw = { true, true, true, true, false, false, true, true, false, false };

    Vector3 VitalPos(Ped p, int i)
    {
        Vector3 b = p.GetBonePosition(VB[i]);
        if (i == 0) b.Z += 0.07f;          // the head bone sits at the base of the skull
        return b;
    }

    // which vital zone (of whom) the aim ray passes through
    int ZoneOnRay(Vector3 o, Vector3 d, out int key)
    {
        key = 0; int zone = Z_NONE; float best = 1.0f, bestT = 1e9f;
        foreach (Trk t in live)
        {
            if (t.dead || t.dist > 70f || !t.ped.Exists()) continue;
            Vector3 c = Sub(t.ped.Position, o); float tc = Dot(c, d);
            if (tc < 0.5f) continue;
            if (Len(Sub(c, new Vector3(d.X * tc, d.Y * tc, d.Z * tc))) > 1.6f) continue;      // not near this person at all
            for (int i = 0; i < VB.Length; i++)
            {
                Vector3 v = Sub(VitalPos(t.ped, i), o); float tv = Dot(v, d); if (tv < 0.5f) continue;
                float q = Len(Sub(v, new Vector3(d.X * tv, d.Y * tv, d.Z * tv))) / VR[i];
                if (q < 1f && (tv < bestT - 0.6f || (Math.Abs(tv - bestT) <= 0.6f && q < best))) { best = q; bestT = tv; zone = VZ[i]; key = t.key; }
            }
        }
        return zone;
    }

    static int ZoneOfBone(int b)
    {
        string n = ((Bone)b).ToString();
        if (n.StartsWith("Head") || n.StartsWith("Neck") || n.Contains("Face") || n == "Spine3") return Z_KILL;      // head, heart
        if (n.Contains("Hand") || n.Contains("Finger") || n.Contains("Forearm") || n.Contains("Upperarm") || n.Contains("ArmRoll")) return Z_ARM;
        if (n.Contains("Thigh") || n.Contains("Calf") || n.Contains("Foot") || n.Contains("Toe")) return Z_LEG;
        return Z_NONE;
    }

    void OnShot(Ped me)
    {
        shotTime = now; shotFocus = focus;
        shotZone = ZoneOnRay(gamePos, gameDir2, out shotKey);
        if (dbg) Log("shot zone " + shotZone + " key " + shotKey + " focus " + focus);
    }

    void WatchHits(Ped me)
    {
        if (now - shotTime > 3.0) { CheckFlee(me); return; }
        foreach (Trk t in live)
        {
            if (!t.ped.Exists()) continue;
            bool hit = false;
            try
            {
                if (Function.Call<bool>("HAS_CHAR_BEEN_DAMAGED_BY_CHAR", t.ped, me, false)) { hit = true; Function.Call("CLEAR_CHAR_LAST_DAMAGE_ENTITY", t.ped); }
            }
            catch { }
            if (hit)
            {
                t.hitTime = now; if (!pending.Contains(t)) pending.Add(t); if (!Down(t.ped) && !(now - hitMarkAt < 0.2 && hitMarkKind > 0)) { hitMarkAt = now; hitMarkKind = 0; }
                // the game says which bone the bullet hit; the aim line through the vitals is the fallback
                int bone = 0; try { Pointer pb = typeof(int); Function.Call("GET_CHAR_LAST_DAMAGE_BONE", t.ped, pb); bone = (int)pb; Function.Call("CLEAR_CHAR_LAST_DAMAGE_BONE", t.ped); } catch { }
                int zone = bone > 0 ? ZoneOfBone(bone) : ((t.key == shotKey && now - shotTime < 0.8) ? shotZone : Z_NONE);
                if (zone == Z_NONE && t.key == shotKey && now - shotTime < 0.8) zone = shotZone;      /* a bone the table does not class (torso ids): what the reticle was on */ t.zone = zone;
                if (dbg) Log("hit key " + t.key + " zone " + zone + " bone " + bone + " focus " + shotFocus + " dist " + F(t.dist));
                if (shotFocus && zone != Z_NONE) Gore(t.ped, bone, zone);      /* the game's own blood effects at the spot that was hit */ if (shotFocus && VitalShots && zone != Z_NONE && !t.ped.isDead)
                {
                    if (zone == Z_KILL) { Function.Call("SET_CHAR_HEALTH", t.ped, 0); meter = Math.Min(1f, meter + FocusVitalGain); }
                    else Incapacitate(t, me, zone == Z_LEG);
                }
            }
            if (!t.dead && now - t.hitTime < 2.5 && Down(t.ped))
            {
                t.dead = true;
                int zone = t.zone;
                hitMarkAt = now; hitMarkKind = 2;
                meter = Math.Min(1f, meter + FocusKillGain);
                Log("kill key " + t.key + " zone " + zone + " armed " + t.armed + " dist " + F(t.dist));
                MaybeKillCam(t, me, zone);
            }
        }
        CheckFlee(me);
    }

    bool Down(Ped p)        // dead, or shot down for good (the game calls him dead only seconds later)
    {
        try { if (p.isDead) return true; return Function.Call<bool>("IS_CHAR_INJURED", p); } catch { return false; }
    }

    void Incapacitate(Trk t, Ped me, bool leg)
    {
        if (t.incap) return;
        t.incap = true; hitMarkAt = now; hitMarkKind = 1; meter = Math.Min(1f, meter + FocusVitalGain);
        try { t.ped.DropCurrentWeapon(); } catch { }
        try { t.ped.ForceRagdoll(leg ? 4500 : 1400, false); } catch { }
        if (!t.cop && !t.mission) t.fleeAt = now + (leg ? 3.0 : 1.2);
        Log("incapacitated key " + t.key + (leg ? " leg" : " arm"));
    }

    void CheckFlee(Ped me)
    {
        foreach (Trk t in live)
        {
            if (t.fleeAt < 0 || now < t.fleeAt) continue;
            if (!t.ped.Exists() || t.ped.isDead) { t.fleeAt = -1; continue; }
            if (t.ped.isRagdoll) { t.fleeAt = now + 0.4; continue; }
            t.fleeAt = -1;
            try { t.ped.Task.ClearAll(); t.ped.Task.FleeFromChar(me); } catch { }
        }
    }

    // ------------------------------------------------------------------ kill camera
    void MaybeKillCam(Trk t, Ped me, int zone)
    {
        if (!EnableKillCam || kcOn || !t.ped.Exists() || me.isInVehicle()) return;
        if (now - lastKillCam < KillCamCooldown) return;
        if (now - t.armedSeen > 4.0 && !t.hostile) return;     // only people who were a threat
        if (t.dist < KillCamMinDist || t.dist > 70f) return;
        bool lastOne = true;
        foreach (Trk o in live) if (o != t && !o.dead && o.hostile && o.dist < 45f && o.ped.Exists() && !o.ped.isDead) { lastOne = false; break; }
        if (!lastOne && zone != Z_KILL && !shotFocus) return;   // mid-fight: only the clean ones
        if (!lastOne && rng.NextDouble() > KillCamChance) return;
        StartKillCam(t.ped, me);
    }

    void StartKillCam(Ped victim, Ped me)
    {
        Vector3 v = victim.GetBonePosition(Bone.Spine3); v.Z += 0.18f;
        Vector3 c = gamePos; Vector3 n = Sub(v, c); float dist = Len(n);
        if (dist < 2.5f) return;
        n = Norm(n);
        Vector3 side = Norm(new Vector3(n.Y, -n.X, 0f)); float sgn = rng.Next(2) == 0 ? 1f : -1f;
        float back = Math.Min(3.2f, dist * 0.5f);
        // on the line the shot travelled (known to be clear), a little off to one side
        kcPos = Add(Add(v, n, -back), side, sgn * 0.42f); kcPos.Z += 0.08f;
        kcDrift = new Vector3(side.X * sgn * 0.16f, side.Y * sgn * 0.16f, 0.03f);
        kcLook = v; kcVictim = victim; kcEnd = now + KillCamSeconds; kcOn = true; lastKillCam = now;
        if (aimCamOn) { CamOff(aimCam); aimCamOn = false; }
        if (killCam == 0 || !Function.Call<bool>("DOES_CAM_EXIST", killCam)) killCam = NewCam();
        CamSet(killCam, kcPos, DirToRot(Norm(Sub(kcLook, kcPos))), 40f); CamOn(killCam);
        kcSetInv = false; try { if (!testGod) { me.Invincible = true; kcSetInv = true; } } catch { }   // nobody shoots Niko dead while the camera is away
        Log("killcam on, dist " + F(dist));
    }

    void UpdateKillCam(Ped me, float dt)
    {
        if (now >= kcEnd || kcVictim == null || !kcVictim.Exists()) { EndKillCam(); return; }
        kcPos = Add(kcPos, kcDrift, dt);
        Vector3 v = kcVictim.GetBonePosition(Bone.Spine3); v.Z += 0.18f;
        kcLook = new Vector3(Ease(kcLook.X, v.X, 5f, dt), Ease(kcLook.Y, v.Y, 5f, dt), Ease(kcLook.Z, v.Z, 5f, dt));
        CamSet(killCam, kcPos, DirToRot(Norm(Sub(kcLook, kcPos))), 40f - 4f * (float)(1.0 - (kcEnd - now) / KillCamSeconds));
    }

    void EndKillCam()
    {
        if (!kcOn) return;
        kcOn = false; lastKillCam = now;
        try { if (killCam != 0) CamOff(killCam); } catch { }
        if (kcSetInv) { try { Player.Character.Invincible = false; } catch { } kcSetInv = false; }
        dolly = 0f; zoom = 1f;
        Log("killcam off");
    }

    // ------------------------------------------------------------------ weapon wheel
    // the weapon pictures packed in gunplay.wtd (tools\make_art.py): the base game's, and the episodes' own ones
    // (type numbers = 20 + EPISODIC_n of their WeaponInfo.xml). Anything else is drawn as its name, never as a texture
    // the file does not have (GET_TEXTURE then gives a white square).
    static readonly int[] IconsBase = { 0, 1, 2, 3, 4, 5, 7, 9, 10, 11, 12, 13, 14, 15, 16, 17, 18 };
    static readonly int[] IconsE1 = { 2, 11, 21, 22, 24, 26, 27, 28 };           // The Lost and Damned
    static readonly int[] IconsE2 = { 9, 21, 29, 30, 31, 32, 33, 34, 35, 36 };   // The Ballad of Gay Tony
    int episode = -1, epForce = -1, iconPage; int[] pageTex; string[] pageName; Dictionary<int, int> wfake = new Dictionary<int, int>();
    int Episode()
    {
        if (epForce >= 0) return epForce;
        try { return Function.Call<int>("GET_CURRENT_EPISODE"); } catch { return 0; }
    }
    static string IconName(int ep, int t)
    {
        if (ep == 1 && Array.IndexOf(IconsE1, t) >= 0) return "gp_e1w" + t;
        if (ep == 2 && Array.IndexOf(IconsE2, t) >= 0) return "gp_e2w" + t;
        return Array.IndexOf(IconsBase, t) >= 0 ? "gp_w" + t : null;
    }
    int WTex(int t) { string n = IconName(episode, t); return n == null ? 0 : Tex(n); }

    static string WName(int t)
    {
        switch (t)
        {
            case 21: return "GRENADE LAUNCHER"; case 22: return "ASSAULT SHOTGUN"; case 24: return "BROKEN POOL CUE";
            case 26: return "SAWED-OFF SHOTGUN"; case 27: return "AUTOMATIC 9MM"; case 28: return "PIPE BOMBS"; case 29: return ".44 PISTOL";
            case 30: return "EXPLOSIVE SHOTGUN"; case 31: return "AUTO SHOTGUN"; case 32: return "ASSAULT SMG"; case 33: return "GOLD SMG";
            case 34: return "LIGHT MACHINE GUN"; case 35: return "ADVANCED SNIPER"; case 36: return "STICKY BOMBS";
            case 0: return "UNARMED"; case 1: return "BASEBALL BAT"; case 2: return "POOL CUE"; case 3: return "KNIFE";
            case 4: return "GRENADES"; case 5: return "MOLOTOVS"; case 7: return "PISTOL"; case 9: return "COMBAT PISTOL";
            case 10: return "PUMP SHOTGUN"; case 11: return "COMBAT SHOTGUN"; case 12: return "MICRO-SMG"; case 13: return "SMG";
            case 14: return "ASSAULT RIFLE"; case 15: return "CARBINE RIFLE"; case 16: return "COMBAT SNIPER"; case 17: return "SNIPER RIFLE";
            case 18: return "ROCKET LAUNCHER";
        }
        return "WEAPON";
    }

    bool WheelInput()
    {
        if (testWheel) return true;
        bool fg = false;
        try { uint pid; GetWindowThreadProcessId(GetForegroundWindow(), out pid); fg = pid == myPid; } catch { }
        if (!fg) return false;
        if (WheelKey != 0 && (GetAsyncKeyState(WheelKey) & 0x8000) != 0) return true;
        return PadWheel != 0 && padOk && (pad.buttons & PadWheel) != 0;
    }

    void Tick2(string sound) { try { Function.Call("PLAY_SOUND_FRONTEND", -1, sound); } catch { } }

    void UpdateWheel(Ped me, bool onFoot, int curType, float dt)
    {
        if (!EnableWheel) return;
        if (curType > 0) lastGunType = curType;
        bool wk = WheelInput();
        if (!wheelOn)
        {
            if (wk && !wkPrev) wkDownAt = now;
            if (wk && wkDownAt >= 0 && now - wkDownAt >= WheelHold && onFoot && !kcOn) { wkDownAt = -1; OpenWheel(me, curType); }
            if (!wk && wkPrev && wkDownAt >= 0)
            {
                // a short tap: put the weapon away, or take the last one out again
                wkDownAt = -1;
                if (onFoot && !Game.isGameKeyPressed(GameKey.Aim) && !(padOk && pad.lt > 70))     // (LB is also the shoulder swap while aiming)
                {
                    if (curType > 0) Function.Call("SET_CURRENT_CHAR_WEAPON", me, 0, true);
                    else if (lastGunType > 0 && Function.Call<bool>("HAS_CHAR_GOT_WEAPON", me, lastGunType)) Function.Call("SET_CURRENT_CHAR_WEAPON", me, lastGunType, true);
                }
            }
        }
        else
        {
            int dx = 0, dy = 0;
            try { Pointer mx = typeof(int), my = typeof(int); Function.Call("GET_MOUSE_INPUT", mx, my); dx = (int)mx; dy = (int)my; } catch { }
            wvx += dx / 110f; wvy += dy / 110f;
            if (padOk) { float sx = pad.rx / 32767f, sy = -pad.ry / 32767f; if (sx * sx + sy * sy > 0.2f) { wvx = sx; wvy = sy; } }
            float mag = (float)Math.Sqrt(wvx * wvx + wvy * wvy);
            if (mag > 1f) { wvx /= mag; wvy /= mag; mag = 1f; }
            if (mag > 0.38f)
            {
                int best = -1; float bd = -9f;
                for (int i = 0; i < 8; i++)
                {
                    float l = (float)Math.Sqrt(WX[i] * WX[i] + WY[i] * WY[i]);
                    float d = (wvx * WX[i] + wvy * WY[i]) / l;
                    if (d > bd) { bd = d; best = i; }
                }
                if (best != wheelSel) { wheelSel = best; Tick2("FRONTEND_MENU_HIGHLIGHT_DOWN_UP"); }
            }
            bool tb = EnableItems && (KeyHeld(TabKey) || (PadTab != 0 && padOk && (pad.buttons & PadTab) != 0));
            if (tb && !tabPrev) { wheelTab ^= 1; wheelSel = -1; wvx = wvy = 0f; Tick2("FRONTEND_MENU_HIGHLIGHT_DOWN_UP"); }
            tabPrev = tb;
            bool k1 = EnableItems && KeyHeld(0x31), k2 = EnableItems && KeyHeld(0x32);            // quick slots: 1 = med kit, 2 = body armour
            if (k1 && !q1Prev) UseItem(me, IT_MED);
            if (k2 && !q2Prev) UseItem(me, IT_ARMOUR);
            q1Prev = k1; q2Prev = k2;
            if (!wk || !onFoot || kcOn) CloseWheel(me, wk ? false : true);
        }
        wkPrev = wk;
    }

    void OpenWheel(Ped me, int curType)
    {
        wheelOn = true; wvx = wvy = 0f; wheelSel = -1; wheelTab = 0; episode = Episode();
        for (int i = 0; i < 6; i++) iTex[i] = Tex("gp_i" + i);
        for (int i = 0; i < 8; i++)
        {
            wType[i] = -1; wClip[i] = 0; wAmmo[i] = 0; wTex[i] = 0;
            try
            {
                GTA.value.Weapon w = me.Weapons.inSlot(WSlot[i]);
                if (w != null && w.isPresent) { wType[i] = (int)w.Type; wAmmo[i] = w.Ammo; if (i != 5 && i != 6) wClip[i] = w.AmmoInClip; }
            }
            catch { }
            if (i == 6 && wType[i] < 0) wType[i] = 0;                 // nothing in the melee slot: his fists
            if (wfake.ContainsKey(i)) { wType[i] = wfake[i]; wAmmo[i] = 99; wClip[i] = 9; }      // (test: any type number in a slot)
            if (wType[i] >= 0) { wTex[i] = WTex(wType[i]); if (wType[i] == curType) wheelSel = i; }
        }
        if (wheelSel < 0 && curType == 0) wheelSel = wType[6] == 0 ? 6 : -1;
        try { Function.Call("SET_GAME_CAMERA_CONTROLS_ACTIVE", false); Function.Call("SET_PLAYER_CAN_USE_COVER", Player, false); wheelCamOff = true; } catch { }
        Tick2("FRONTEND_MENU_SELECT_FORWARD");
        if (dbg) Log("wheel open, episode " + episode + ": " + wType[0] + " " + wType[1] + " " + wType[2] + " " + wType[3] + " " + wType[4] + " " + wType[5] + " " + wType[6] + " " + wType[7] + " sel " + wheelSel);
    }

    // a weapon change: forcing the new gun into the hand while the aim task runs leaves the old gun's aim pose (a
    // rifle held out one-armed like a pistol), so while aiming the game makes the change itself
    void PickWeapon(Ped me, int type)
    {
        bool aiming = Game.isGameKeyPressed(GameKey.Aim) || (padOk && pad.lt > 70);
        bool cover = false; try { cover = Function.Call<bool>("IS_PED_IN_COVER", me); } catch { }
        if (dbg) Log("pick weapon " + type + " aiming " + aiming + " cover " + cover + " mode " + swapMode);
        if (!aiming || swapMode == 0) Function.Call("SET_CURRENT_CHAR_WEAPON", me, type, true);
        else if (swapMode == 1 || cover) Function.Call("SET_CURRENT_CHAR_WEAPON", me, type, false);      // (clearing his tasks would pull him out of cover)
        else
        {
            // the new gun in his hand and his tasks cleared: the game takes the aim again at once with the new gun's
            // own aim animations; for the few frames the aim is gone this camera (and the mirror) stay where they were
            Function.Call("SET_CURRENT_CHAR_WEAPON", me, type, true); Function.Call("CLEAR_CHAR_TASKS_IMMEDIATELY", me);
            if (aimCamOn || aimT > 0.5f) { swapHold = true; swapLeft = false; swapAt = now; }
        }
    }

    void CloseWheel(Ped me, bool apply)
    {
        if (apply && me != null && wheelSel >= 0 && wheelTab == 0 && wType[wheelSel] >= 0)
        {
            PickWeapon(me, wType[wheelSel]);
            if (dbg) Log("wheel pick slot " + wheelSel + " type " + wType[wheelSel]);
        }
        else if (apply && me != null && wheelSel >= 0 && wheelTab == 1 && ISlot[wheelSel] >= 0) UseItem(me, ISlot[wheelSel]);
        for (int i = 0; i < 6; i++) { if (iTex[i] > 0) { try { Function.Call("RELEASE_TEXTURE", iTex[i]); } catch { } iTex[i] = 0; } }
        for (int i = 0; i < 8; i++) { if (wTex[i] > 0) { try { Function.Call("RELEASE_TEXTURE", wTex[i]); } catch { } wTex[i] = 0; } }
        wheelOn = false; testWheel = false;
        if (wheelCamOff) { try { Function.Call("SET_GAME_CAMERA_CONTROLS_ACTIVE", true); Function.Call("SET_PLAYER_CAN_USE_COVER", Player, true); } catch { } wheelCamOff = false; }
    }

    // text: centre x, the line's vertical middle y (fractions), size = cap height as a fraction of the screen height
    void Box(float cx, float cy, float w, float h, float t, int r, int g, int b, int a)      // an outline, t = line thickness (fraction of height)
    {
        float tw = t / aspect;
        Rect(cx - w / 2f, cy - h / 2f, w, t, r, g, b, a); Rect(cx - w / 2f, cy + h / 2f - t, w, t, r, g, b, a);
        Rect(cx - w / 2f, cy - h / 2f + t, tw, h - 2f * t, r, g, b, a); Rect(cx + w / 2f - tw, cy - h / 2f + t, tw, h - 2f * t, r, g, b, a);
    }

    // words in the game's bold caps face (font 6), numbers in its HUD numerals (font 4)
    void Txt(string s, float x, float y, float size, int r, int g, int b, int a) { TxtF(WheelFontId, s, x, y, size, r, g, b, a); }
    // the width (fraction of the screen width) the game will draw this text at, in font 6 at this size; -1 if unknown
    float TxtWidth(string s, float size)
    {
        try
        {
            float sc = size * WheelText / 0.0463f;
            Function.Call("SET_TEXT_FONT", WheelFontId); Function.Call("SET_TEXT_SCALE", sc, sc);
            float w = Function.Call<float>("GET_STRING_WIDTH_WITH_STRING", "STRING", s);
            return w > 0f && w < 2f ? w : -1f;
        }
        catch { return -1f; }
    }
    readonly Dictionary<string, float> widthCache = new Dictionary<string, float>();
    float Width(string s, float size)        // measured once per text, size and episode (the episodes have their own fonts)
    {
        string k = s + "|" + size + "|" + episode + "|" + WheelFontId; float w;
        if (widthCache.TryGetValue(k, out w)) return w;
        w = TxtWidth(s, size);
        if (w < 0f) w = s.Length * size * 0.80f / aspect;      // (no measure: font 6 caps are about 0.8 of their height wide)
        widthCache[k] = w; return w;
    }
    // s in one line if it fits maxW, else two lines split between words (the split that makes the wider line narrowest)
    string[] Wrap(string s, float size, float maxW)
    {
        if (Width(s, size) <= maxW) return new string[] { s };
        string[] best = null; float bw = 9f;
        for (int i = 0; i < s.Length; i++)
        {
            if (s[i] != ' ') continue;
            string l1 = s.Substring(0, i), l2 = s.Substring(i + 1); float m = Math.Max(Width(l1, size), Width(l2, size));
            if (m < bw) { bw = m; best = new string[] { l1, l2 }; }
        }
        return best ?? new string[] { s };
    }
    // the short forms used only when a name cannot fit its slot in two lines
    static string ShortName(string s)
    {
        switch (s)
        {
            case "EXPLOSIVE SHOTGUN": return "EXPL. SHOTGUN"; case "SAWED-OFF SHOTGUN": return "SAWED-OFF"; case "LIGHT MACHINE GUN": return "LMG";
            case "GRENADE LAUNCHER": return "GRENADE L."; case "ADVANCED SNIPER": return "ADV. SNIPER"; case "ROCKET LAUNCHER": return "RPG";
        }
        return s.Length > 10 ? s.Substring(0, 9) + "." : s;
    }
    const float LineGap = 1.45f;      // line pitch, in cap heights
    // centred lines at one fixed size around y; returns how many lines it drew
    int TxtLines(string[] ls, float x, float y, float size, int r, int g, int b, int a)
    {
        float lh = size * LineGap, y0 = y - lh * (ls.Length - 1) * 0.5f;
        for (int i = 0; i < ls.Length; i++) Txt(ls[i], x, y0 + lh * i, size, r, g, b, a);
        return ls.Length;
    }
    // a name inside a slot: fixed size, at most two lines; a short form if even two lines are too wide
    void TxtBox(string s, float x, float y, float size, float maxW, int r, int g, int b, int a)
    {
        string[] ls = Wrap(s, size, maxW); bool fits = true; foreach (string l in ls) if (Width(l, size) > maxW) fits = false;
        if (!fits) ls = Wrap(ShortName(s), size, maxW);
        TxtLines(ls, x, y, size, r, g, b, a);
    }
    void Num(string s, float x, float y, float size, int r, int g, int b, int a) { TxtF(4, s, x, y, size, r, g, b, a); }
    void TxtF(int font, string s, float x, float y, float size, int r, int g, int b, int a)
    {
        if (a <= 0 || s == null || s.Length == 0) return;
        // measured in game: font 6 caps are 0.0463 of the screen height per unit of scale and start 0.19 of their height
        // below the y given; the HUD numerals: 0.0397 and 0.28
        float per = font != 4 ? 0.0463f : 0.0397f, top = font != 4 ? 0.19f : 0.28f;
        float sc = size * WheelText / per;
        Function.Call("SET_TEXT_FONT", font);
        Function.Call("SET_TEXT_SCALE", sc, sc);
        Function.Call("SET_TEXT_COLOUR", r, g, b, a > 255 ? 255 : a);
        Function.Call("SET_TEXT_CENTRE", true);
        Function.Call("SET_TEXT_DROPSHADOW", false, 0, 0, 0, 0);
        Function.Call("SET_TEXT_EDGE", false, 0, 0, 0, 0);
        Function.Call("SET_TEXT_WRAP", 0.0f, 1.0f);
        Function.Call("DISPLAY_TEXT_WITH_LITERAL_STRING", x, y - size * (0.5f + top) - WheelTextUp, "STRING", s);
    }

    int PropIndex(Ped me, int slot) { try { Pointer p = typeof(int); Function.Call("GET_CHAR_PROP_INDEX", me, slot, p); return (int)p; } catch { return -1; } }

    void UseItem(Ped me, int it)
    {
        try
        {
            if (it == IT_ARMOUR)
            {
                if (armourKits <= 0 || me.Armor >= 100) return;
                Function.Call("ADD_ARMOUR_TO_CHAR", me, 100); armourKits--;
            }
            else if (it == IT_MED)
            {
                Pointer ph = typeof(int); Function.Call("GET_CHAR_HEALTH", me, ph); int h = (int)ph;
                if (medKits <= 0 || h >= 200) return;
                Function.Call("SET_CHAR_HEALTH", me, Math.Min(200, h + 60)); medKits--;
            }
            else if (it == IT_HAT || it == IT_GLASSES)
            {
                int slot = it == IT_HAT ? 0 : 1, cur = PropIndex(me, slot);
                if (cur >= 0) { if (it == IT_HAT) hatIdx = cur; else glassIdx = cur; Function.Call("CLEAR_CHAR_PROP", me, slot); }
                else { int want = it == IT_HAT ? hatIdx : glassIdx; Function.Call("SET_CHAR_PROP_INDEX", me, slot, want >= 0 ? want : 0); }
            }
            else if (it == IT_TORCH) torchOn = !torchOn;
            else if (it == IT_GLOVES)
            {
                if (GloveCount(me) < 2) { Log("item GLOVES: this character has no gloves"); return; }
                int g = GloveOn(me) ? 0 : 1; Function.Call("SET_CHAR_COMPONENT_VARIATION", me, 4, g, 0); glovesWanted = g;
            }
            Tick2("FRONTEND_MENU_SELECT_FORWARD"); SaveState();
            Log("item " + IName[it] + ": kits " + armourKits + "/" + medKits + " hat " + PropIndex(me, 0) + " glasses " + PropIndex(me, 1) + " torch " + torchOn);
        }
        catch (Exception ex) { Log("item: " + ex.Message); }
    }

    // the gloves: the hand component (4) of the player's model; Niko has two (bare hands, fingerless gloves)
    static int GloveCount(Ped me) { try { return Function.Call<int>("GET_NUMBER_OF_CHAR_DRAWABLE_VARIATIONS", me, 4); } catch { return 0; } }
    static bool GloveOn(Ped me) { try { return Function.Call<int>("GET_CHAR_DRAWABLE_VARIATION", me, 4) == 1; } catch { return false; } }

    void DrawTorch(Ped me)          // a light held out in front of him (where he aims, when he aims)
    {
        Vector3 c = me.GetBonePosition(Bone.Spine3); Vector3 d = aimT > 0.5f ? gameDir2 : me.Direction;
        Function.Call("DRAW_LIGHT_WITH_RANGE", c.X + d.X * 1.8f, c.Y + d.Y * 1.8f, c.Z + d.Z * 1.8f + 0.25f, 255, 244, 214, TorchRange, TorchPower);
    }

    string StateFile { get { return Path.Combine(gameDir, "scripts\\Gunplay.state"); } }
    void LoadState()
    {
        try
        {
            if (!File.Exists(StateFile)) return;
            foreach (string ln in File.ReadAllLines(StateFile))
            {
                int eq = ln.IndexOf('='); if (eq < 1) continue; int v; if (!int.TryParse(ln.Substring(eq + 1).Trim(), out v)) continue;
                switch (ln.Substring(0, eq).Trim()) { case "armour": armourKits = v; break; case "med": medKits = v; break; case "hat": hatIdx = v; break; case "glasses": glassIdx = v; break; case "gloves": glovesWanted = v; break; }
            }
        }
        catch { }
    }
    void SaveState() { try { File.WriteAllText(StateFile, "armour=" + armourKits + "\r\nmed=" + medKits + "\r\nhat=" + hatIdx + "\r\nglasses=" + glassIdx + "\r\ngloves=" + glovesWanted + "\r\n"); } catch { } }

    void CheckRestock()             // saving at a safehouse refills what he carries
    {
        bool sv = false; try { sv = Function.Call<bool>("DID_SAVE_COMPLETE_SUCCESSFULLY"); } catch { }
        if (!saveInit) { saveInit = true; savePrev = sv; return; }
        if (sv && !savePrev && (armourKits < ItemMax || medKits < ItemMax)) { armourKits = Math.Max(armourKits, ItemMax); medKits = Math.Max(medKits, ItemMax); SaveState(); Log("kits restocked (game saved)"); }
        savePrev = sv;
    }

    void DrawWheel(Ped me, int hp)
    {
        float a = wheelT; int A = (int)(255 * a);
        const float cx = 0.5f, cy = 0.49f, px = 1f / 1080f;
        Rect(0f, 0f, 1f, 1f, 10, 10, 12, (int)(150 * a));
        Spr2(tVig, 0.5f, 0.5f, 1.04f, 1.04f, 0, 0, 0, (int)(190 * a));
        if (EnableBars && !Function.Call<bool>("IS_HELP_MESSAGE_BEING_DISPLAYED")) { float keep = barsT; barsT = a; DrawBars(me, hp); barsT = keep; }
        Spr(tCircle, cx, cy, 0.530f, 255, 255, 255, (int)(44 * a));

        // the two tabs, and above them the button that switches between them
        float th = 0.036f, ty = 0.104f, w0 = 0.090f, w1 = Lang != "en" ? 0.090f : 0.066f, gap = 0.002f, x0 = cx - (w0 + w1 + gap) / 2f;
        if (!EnableItems) x0 = cx - w0 / 2f;
        for (int t = 0; t < (EnableItems ? 2 : 1); t++)
        {
            float tx = t == 0 ? x0 : x0 + w0 + gap, twd = t == 0 ? w0 : w1; bool on = wheelTab == t;
            Rect(tx, ty - th / 2f, twd, th, on ? 255 : 26, on ? 255 : 26, on ? 255 : 30, (int)((on ? 245 : 175) * a));
            Txt(T(t == 0 ? "WEAPONS" : "ITEMS"), tx + twd / 2f, ty, 0.0165f, on ? 16 : 255, on ? 16 : 255, on ? 18 : 255, A);
        }
        bool onPad = padOk && (pad.buttons & PadWheel) != 0;
        float kw = 0.022f, kh = 0.026f, ky = 0.064f;
        if (EnableItems) { Rect(cx - kw / 2f, ky - kh / 2f, kw, kh, 235, 235, 235, (int)(230 * a)); Txt(onPad ? "RB" : "Q", cx, ky, 0.0125f, 16, 16, 18, A); }

        float sw = 0.176f / aspect, sh = 0.111f, strip = 0.030f;
        int hat = -1, glasses = -1;
        if (wheelTab == 1) { hat = PropIndex(me, 0); glasses = PropIndex(me, 1); }
        for (int i = 0; i < 8; i++)
        {
            bool sel = i == wheelSel; float k = sel ? 1.05f : 1f;
            float x = cx + WX[i] / aspect, y = cy + WY[i], w = sw * k, h = sh * k;
            int tex = 0; string label = null; bool digits = false, has, spent = false;
            if (wheelTab == 0)
            {
                has = wType[i] >= 0; tex = wTex[i];
                if (has && wType[i] >= 4 && i != 6) { digits = true; label = i == 5 ? wAmmo[i].ToString() : wClip[i] + "  " + Math.Max(0, wAmmo[i] - wClip[i]); }
            }
            else
            {
                int it = ISlot[i]; has = it >= 0;
                if (has)
                {
                    tex = iTex[it];
                    if (it == IT_ARMOUR) { label = armourKits.ToString(); digits = true; spent = armourKits <= 0; }
                    else if (it == IT_MED) { label = medKits.ToString(); digits = true; spent = medKits <= 0; }
                    else if (it == IT_HAT) label = hat >= 0 ? "ON" : "OFF";
                    else if (it == IT_GLASSES) label = glasses >= 0 ? "ON" : "OFF";
                    else if (it == IT_GLOVES) { if (GloveCount(me) < 2) { label = "N/A"; spent = true; } else label = GloveOn(me) ? "ON" : "OFF"; }
                    else label = torchOn ? "ON" : "OFF";
                }
            }
            if (sel)
            {
                Rect(x - w / 2f, y - h / 2f, w, h, 222, 222, 222, (int)(120 * a));
                Spr2(tGrad, x, y, w, h, 255, 255, 255, (int)(170 * a));
            }
            else Rect(x - w / 2f, y - h / 2f, w, h, 54, 54, 58, (int)(122 * a));
            if (has)
            {
                float ih = h * 0.60f, iy = y - (label != null ? strip * k * 0.5f : 0f);
                if (tex > 0) Spr2(tex, x, iy, ih * 2f / aspect, ih, 255, 255, 255, (int)((spent ? 95 : 245) * a));
                else if (wheelTab == 0 && IconName(episode, wType[i]) == null) TxtBox(WName(wType[i]), x, iy, 0.0118f, w * 0.86f, sel ? 22 : 235, sel ? 22 : 235, sel ? 24 : 235, (int)(245 * a));      // no picture for it: its name
                if (label != null)
                {
                    float sy = y + h / 2f - strip * k;
                    Rect(x - w / 2f, sy, w, strip * k, 18, 18, 20, (int)(215 * a));
                    if (digits) Num(label, x, sy + strip * k * 0.5f, 0.0150f, 255, 255, 255, A); else Txt(T(label), x, sy + strip * k * 0.5f, 0.0140f, 255, 255, 255, A);
                }
            }
            else
            {
                float pl = 0.0075f;
                Rect(x - pl / aspect, y - px * 0.75f, 2f * pl / aspect, px * 1.5f, 215, 215, 215, (int)(130 * a));
                Rect(x - px * 0.75f / aspect, y - pl, px * 1.5f / aspect, 2f * pl, 215, 215, 215, (int)(130 * a));
            }
            if (sel) Box(x, y, w, h, px * 3f, 255, 255, 255, A); else Box(x, y, w, h, px, 215, 215, 215, (int)(64 * a));
        }

        // centre: what the chosen slot holds
        int s = wheelSel;
        if (s >= 0)
        {
            string n1, n2; bool dim = false;
            if (wheelTab == 0) { if (wType[s] >= 0) { n1 = wType[s] == 0 ? T("UNARMED") : WName(wType[s]); n2 = T(WKind(wType[s], s)); } else { n1 = T("EMPTY"); dim = true; n2 = T(WCat[s]); } }
            else { int it = ISlot[s]; if (it >= 0) { n1 = T(IName[it]); n2 = T(ICat[it]); } else { n1 = T("EMPTY"); n2 = ""; dim = true; } }
            float midW = 2f * ((WX[2] - 0.176f * 0.5f * 1.05f) / aspect - 0.012f);      // between the left and right slots (a chosen one is 5 % bigger), 0.012 clear of each
            // one size for every name: a long one goes onto two lines and the category line moves down with it
            const float NameSize = 0.0240f; string[] nl = Wrap(n1, NameSize, midW);
            float lift = (nl.Length - 1) * NameSize * LineGap * 0.5f;
            TxtLines(nl, cx, cy - 0.008f - lift * 0.4f, NameSize, dim ? 205 : 255, dim ? 205 : 255, dim ? 205 : 255, A);
            Txt(n2, cx, cy + 0.030f + lift * 1.6f, 0.0165f, 200, 200, 200, (int)(230 * a));
        }

        // quick slots (bottom right; the radar has the bottom left): 1 = med kit, 2 = body armour
        float qw = 0.100f / aspect, qh = 0.096f, qy = 0.862f;
        for (int q = 0; q < 2; q++)
        {
            float qx = 0.886f + q * (qw + 0.008f); int it = q == 0 ? IT_MED : IT_ARMOUR, n = q == 0 ? medKits : armourKits;
            Rect(qx - qw / 2f, qy - qh / 2f, qw, qh, 54, 54, 58, (int)(122 * a));
            if (iTex[it] > 0) Spr2(iTex[it], qx, qy - strip * 0.5f, qh * 0.56f * 2f / aspect, qh * 0.56f, 255, 255, 255, (int)((n > 0 ? 245 : 95) * a));
            Rect(qx - qw / 2f, qy + qh / 2f - strip, qw, strip, 18, 18, 20, (int)(215 * a));
            Num(n.ToString(), qx, qy + qh / 2f - strip * 0.5f, 0.0150f, 255, 255, 255, A);
            Box(qx, qy, qw, qh, px, 215, 215, 215, (int)(64 * a));
            float hk = 0.026f, hy = qy + qh / 2f + 0.026f;
            Rect(qx - hk / (2f * aspect), hy - hk / 2f, hk / aspect, hk, 235, 235, 235, (int)(230 * a));
            Txt(q == 0 ? "1" : "2", qx, hy, 0.0135f, 16, 16, 18, A);
        }
    }

    void DrawIconPage()          // test: every weapon picture in gunplay.wtd with its name, and one missing one
    {
        if (pageTex == null)
        {
            List<string> ns = new List<string>();
            foreach (int t in IconsBase) ns.Add("gp_w" + t); foreach (int t in IconsE1) ns.Add("gp_e1w" + t); foreach (int t in IconsE2) ns.Add("gp_e2w" + t);
            pageName = ns.ToArray(); pageTex = new int[pageName.Length];
            for (int i = 0; i < pageName.Length; i++) pageTex[i] = Tex(pageName[i]);
        }
        Rect(0f, 0f, 1f, 1f, 40, 44, 52, 255);
        int cols = 7; float cw = 1f / cols, ch = 0.155f;
        for (int i = 0; i <= pageName.Length; i++)
        {
            float x = cw * (i % cols + 0.5f), y = 0.06f + ch * (i / cols + 0.5f);
            Rect(x - cw * 0.46f, y - ch * 0.45f, cw * 0.92f, ch * 0.9f, 60, 64, 74, 255);
            if (i < pageName.Length) { Spr2(pageTex[i], x, y + 0.01f, 0.11f * 2f / aspect, 0.11f, 255, 255, 255, 255); Txt(pageName[i], x, y - ch * 0.38f, 0.0140f, 255, 220, 40, 255); }
            else { Txt("NO PICTURE (TYPE 99)", x, y - ch * 0.38f, 0.0140f, 255, 220, 40, 255); Txt(WName(99), x, y + 0.01f, 0.0118f, 235, 235, 235, 245); }
        }
    }

    int glyphFont = -1;
    void DrawGlyphPage()          // test (glyphs <font>): every character 0x80-0xFF of one font, to see which glyphs the font really has
    {
        Rect(0f, 0f, 1f, 1f, 30, 30, 34, 235);
        for (int row = 0; row < 8; row++)
            for (int col = 0; col < 16; col++)
            {
                int code = 0x80 + row * 16 + col; float x = 0.10f + col * 0.052f, y = 0.12f + row * 0.105f;
                TxtF(glyphFont, System.Text.Encoding.Default.GetString(new byte[] { (byte)code }), x, y, 0.040f, 255, 255, 255, 255);
                TxtF(4, code.ToString("X2"), x, y + 0.045f, 0.012f, 255, 220, 40, 255);
            }
    }

    void DrawFontPage()          // test: every font at two sizes with reference lines, to measure them
    {
        Rect(0f, 0f, 1f, 1f, 30, 30, 34, 235);
        for (int f = 0; f < 8; f++)
        {
            float y = 0.06f + f * 0.115f;
            Rect(0.02f, y, 0.96f, 1f / 1080f, 255, 0, 0, 255);
            for (int k = 0; k < 2; k++)
            {
                float sc = k == 0 ? 0.35f : 0.70f;
                Function.Call("SET_TEXT_FONT", f); Function.Call("SET_TEXT_SCALE", sc, sc); Function.Call("SET_TEXT_COLOUR", 255, 255, 255, 255);
                Function.Call("SET_TEXT_CENTRE", false); Function.Call("SET_TEXT_DROPSHADOW", false, 0, 0, 0, 0); Function.Call("SET_TEXT_EDGE", false, 0, 0, 0, 0);
                Function.Call("SET_TEXT_WRAP", 0.0f, 1.0f);
                Function.Call("DISPLAY_TEXT_WITH_LITERAL_STRING", k == 0 ? 0.03f : 0.40f, y, "STRING", "F" + f + " WEAPONS Pistol 17 383");
            }
        }
    }

    // ------------------------------------------------------------------ HUD
    // The shoulder swap (ProperCoverandDrive-By) only moves the camera. GunplayMirror.asi mirrors his drawn pose and the gun
    // while this says so; without the plugin (file deleted) the call fails once and that is the end of it.
    void UpdateMirror(Ped me, bool onFoot)
    {
        if (mirBroken) return;
        bool cover = false; try { cover = Function.Call<bool>("IS_PED_IN_COVER", me); } catch { }      // cover poses belong to their side of the wall: never mirrored
        bool aimCam = aimSide && aimT > 0.5f && onFoot && !kcOn && !cover;
        if (swapHold) { } else if (!aimCam) mirLeft = false; else if (camSide > 0.06f) mirLeft = true; else if (camSide < -0.06f) mirLeft = false;
        bool on = mirMode == 2 || (mirMode == 1 && mirLeft);
        try
        {
            int addr = PedAddr(me); if (addr == 0) on = false;
            Vector3 p = me.Position; mirState = GM_Set(on ? 1 : 0, addr, mirDbg, p.X, p.Y, p.Z);
            if (dbg && on != mirWas) Log("mirror " + on + " side " + F(camSide) + " state " + mirState.ToString("X")); mirWas = on;
        }
        catch (Exception e) { mirBroken = true; Log("shoulder mirror plugin not loaded (" + e.GetType().Name + "): camera-only swap"); }
    }

    // the game hides its HUD (the setting, a scripted scene with the black borders): no reticle, idle dot or hit ticks either
    void CheckHud()
    {
        if (now < nextHudCheck) return; nextHudCheck = now + 0.1;
        bool off = false, ph = false;
        try { off = !Function.Call<bool>("IS_HUD_PREFERENCE_SWITCHED_ON") || Function.Call<bool>("ARE_WIDESCREEN_BORDERS_ACTIVE"); } catch { }

        hudOff = off; phoneUp = ph;
        if (dbg && off != hudOffWas) Log("hud hidden " + off); hudOffWas = off;
    }

    void DrawHitMarker()         // four ticks over the reticle, for a moment: white = hit, yellow = put down alive, red = killed
    {
        double age = now - hitMarkAt; if (age < 0 || age > HitMarkTime) return;
        float t = (float)(age / HitMarkTime); int a = (int)(255 * (1f - Smooth(0.6f, 1f, t)));
        float size = 64f / 1080f * (1.14f - 0.14f * Clamp01(t * 5f)) * ReticleScale; int tx = tCross2 > 0 ? tCross2 : tCross;
        if (hitMarkKind == 2) Spr(tx, 0.5f, 0.5f - retUp / 1080f, size, 224, 44, 44, a); else if (hitMarkKind == 1) Spr(tx, 0.5f, 0.5f - retUp / 1080f, size, 238, 208, 52, a); else Spr(tx, 0.5f, 0.5f - retUp / 1080f, size, 246, 246, 246, a);
    }

    // a kill that completes a few frames after the hit (the people scan drops the dead): watched here until it does
    void CheckPending(Ped me)
    {
        for (int i = pending.Count - 1; i >= 0; i--)
        {
            Trk t = pending[i];
            if (t.dead || now - t.hitTime > 3.5) { pending.RemoveAt(i); continue; }
            bool gone = !t.ped.Exists();
            if (!gone && !Down(t.ped)) continue;
            t.dead = true; pending.RemoveAt(i);
            hitMarkAt = now; hitMarkKind = 2; meter = Math.Min(1f, meter + FocusKillGain);
            Log("kill (after the hit) key " + t.key + " zone " + t.zone);
            if (!gone) MaybeKillCam(t, me, t.zone);
        }
    }

    bool AimOnPed()              // is the aim line on somebody's body?
    {
        foreach (Trk t in live)
        {
            if (t.dead || t.dist > 70f || !t.ped.Exists()) continue;
            try { if (Function.Call<bool>("IS_PLAYER_FREE_AIMING_AT_CHAR", Player, t.ped) || Function.Call<bool>("IS_PLAYER_TARGETTING_CHAR", Player, t.ped)) return true; } catch { }      /* the game's own answer first */ Vector3 c = Sub(t.ped.Position, gamePos); float tc = Dot(c, gameDir2); if (tc < 0.5f) continue;
            if (Len(Sub(c, new Vector3(gameDir2.X * tc, gameDir2.Y * tc, gameDir2.Z * tc))) > 1.3f) continue;
            for (int i = 0; i < AB.Length; i++)
            {
                Vector3 v = Sub(t.ped.GetBonePosition(AB[i]), gamePos); float tv = Dot(v, gameDir2); if (tv < 0.3f) continue;
                if (Len(Sub(v, new Vector3(gameDir2.X * tv, gameDir2.Y * tv, gameDir2.Z * tv))) < 0.30f) return true;
            }
        }
        return false;
    }

    void RectPx(float x0, float y0, float x1, float y1, int r, int g, int b, int a)      // a rectangle given in pixels of a 1080-line screen around the screen centre, snapped to this screen's pixels
    {
        float sc = resH / 1080f, cx = resW / 2f, cy = resH / 2f;
        float ax = (float)Math.Round(cx + x0 * sc), bx = (float)Math.Round(cx + x1 * sc), ay = (float)Math.Round(cy + y0 * sc), by = (float)Math.Round(cy + y1 * sc);
        if (bx <= ax) bx = ax + 1f; if (by <= ay) by = ay + 1f;
        Rect(ax / resW, ay / resH, (bx - ax) / resW, (by - ay) / resH, r, g, b, a);
    }
    void Dash(float x0, float y0, float x1, float y1, int r, int g, int b, int al)       // a dash with its dark edge
    {
        y0 -= retUp; y1 -= retUp; RectPx(x0 - 1f, y0 - 1f, x1 + 1f, y1 + 1f, 12, 12, 16, (int)(al * 0.6f));
        RectPx(x0, y0, x1, y1, r, g, b, al);
    }

    // The reticles of GTA 6, measured frame by frame in the 4K footage (sizes in pixels of a 1080-line screen):
    //   handguns   three dashes - left, right and below. The gap is the spread: wide and faint as the gun comes up, thrown
    //              open by every shot and closed again in a quarter of a second, wider on the move, tighter crouched
    //   SMGs       the same with a centre dot (also the drive-by reticle)
    //   rifles     a dot. Over a person a ring drops in around it, large and faint, and closes to a tight circle;
    //              automatic fire pushes the ring out and it drifts back. In Focus: the dot in a tight ring
    //   shotguns   two arcs, thrown apart by the shot (faint for a moment) and drifting back over half a second
    // While the hit ticks show, the reticle steps back; a yellow tick runs its colour through it.
    void DrawReticle(int style, bool always)
    {
        float a = always ? 1f : Clamp01(Math.Max(aimT * 1.6f, now - lastShot < 0.6 ? 1f : 0f));
        float k = ReticleScale, PX = 1f / 1080f, since = (float)(now - lastShot);
        if (IdleDot && !always && a < 1f && style != 3) Spr(tDot, 0.5f, 0.5f, 0.0112f * k, 255, 255, 255, (int)(190 * (1f - a)));
        int al = (int)(255 * a); if (al <= 0 && style != 3) return;
        int r = 255, g = 255, b = 255; double hm = now - hitMarkAt; bool mark = hm >= 0 && hm < HitMarkTime;
        if (mark && hitMarkKind == 1) { r = 238; g = 208; b = 52; }
        float back = mark && hitMarkKind != 1 ? 0.5f : 1f;                           // steps back under the white / red ticks
        float kick = 0.45f + 0.55f * Smooth(0.03f, 0.13f, since);                   // faint for a moment as the shot throws it open
        float aimIn = always ? 0f : 1f - Clamp01(aimT);
        if (style == 4)
        {
            float gap = 29f + 14f * Math.Min(bloom, 1.6f) + 6f * moveT + 9f * aimIn + (mark && hitMarkKind == 1 ? 4f : 0f);
            int aa = (int)(al * kick * back * (0.45f + 0.55f * (1f - aimIn)));
            Spr(tArcL, 0.5f - gap * PX * k / aspect, 0.5f, 64f * PX * k, r, g, b, aa);
            Spr(tArcR, 0.5f + gap * PX * k / aspect, 0.5f, 64f * PX * k, r, g, b, aa);
            return;
        }
        if (style == 3)
        {
            if (focus)
            {
                Spr(tRing, 0.5f, 0.5f, 0.0165f * k, r, g, b, (int)(al * back)); Spr(tDot, 0.5f, 0.5f, 0.0112f * k, r, g, b, al);
                return;
            }
            float drop = onPed ? 19.5f * (float)Math.Exp(-(now - onPedAt) * 9.0) : 0f;         // drops in from 30 px
            float rr = 10.5f + drop + 14.5f * bloom;
            float pres = Math.Max(ringT * Clamp01((float)(now - onPedAt) * 12f + (onPed ? 0f : 1f)), Clamp01(bloom * 2.5f)), ra = pres;
            ra *= 0.5f + 0.5f * (1f - Clamp01((rr - 10.5f) / 22f));                              // the wider, the fainter
            if (pres < 0.97f) Spr(tDot, 0.5f, 0.5f, 0.0112f * k, r, g, b, (int)(Math.Max(al, IdleDot ? 190 : 0) * (1f - pres)));
            if (ra > 0.02f)
            {
                int tx = rr <= 15f ? tRing2 : (rr <= 27f ? tRing3 : tRing4); float tr = rr <= 15f ? 11.3f : (rr <= 27f ? 27f : 56f), tc = rr <= 15f ? 32f : (rr <= 27f ? 64f : 128f);
                Spr(tx, 0.5f, 0.5f, rr / tr * tc * PX * k, r, g, b, (int)(al * ra * back));
            }
            return;
        }
        // handguns and SMGs: the three dashes
        {
            float gap = ((ducking ? 4.5f : 7f) + 15f * Math.Min(bloom, 1.35f) + 7f * moveT + 14f * aimIn) * k, ln = 11f * k, t0 = -1.4f * k, t1 = 1.6f * k;
            int aa = (int)(al * (style == 2 ? 0.6f + 0.4f * kick : kick) * back * (0.4f + 0.6f * (1f - aimIn)));
            Dash(-gap - ln, t0, -gap, t1, r, g, b, aa); Dash(gap, t0, gap + ln, t1, r, g, b, aa); Dash(t0, gap, t1, gap + ln, r, g, b, aa);
            if (style == 2 || always) Spr(tDot, 0.5f, 0.5f - retUp / 1080f, 0.0100f * k, r, g, b, (int)(al * back));
        }
    }

    void DrawBars(Ped me, int hp)
    {
        int a = (int)(255 * barsT);
        float x = BarsX, y = BarsY, bh = 0.0111f, hw = 0.0958f, gap = 0.0016f;
        float hfrac = Clamp01((hp - 100) / 100f);
        // health: two segments
        Spr(tHeart, x - 0.0102f, y, 0.0245f, 159, 201, 166, a);
        float seg = (hw - gap) / 2f;
        for (int i = 0; i < 2; i++)
        {
            float sx = x + i * (seg + gap), fill = Clamp01(hfrac * 2f - i);
            Rect(sx, y - bh / 2f, seg, bh, 64, 94, 75, (int)(a * 0.62f));
            Rect(sx, y - bh / 2f, seg * fill, bh, 159, 201, 166, a);
        }
        int armour = 0; try { armour = me.Armor; } catch { }
        if (armour > 0) Rect(x, y - bh / 2f - 0.0052f, hw * Clamp01(armour / 100f), 0.0030f, 151, 201, 206, a);
        // Focus: only while it matters
        bool showFocus = EnableFocus && (focus || meter < 0.999f || now - emptyFlash < 1.0);
        if (showFocus)
        {
            float fy = y + 0.0278f, fw = 0.0771f;
            if (now - emptyFlash < 0.6) { int fa = (int)(150 * (1.0 - (now - emptyFlash) / 0.6)); Rect(x - 0.0235f, y - 0.019f, hw + 0.031f, 0.066f, 153, 69, 69, (int)(fa * barsT)); }
            Spr(tEye, x - 0.0102f, fy, 0.0245f, 215, 197, 121, a);
            Rect(x, fy - bh / 2f, fw, bh, 127, 106, 18, (int)(a * 0.62f));
            Rect(x, fy - bh / 2f, fw * Clamp01(meter), bh, 206, 169, 13, a);
        }
    }

    void DrawVitals(Ped me)
    {
        float pulse = 0.88f + 0.12f * (float)Math.Sin(now * 7.0);
        int shown = 0;
        foreach (Trk t in live)
        {
            if (t.dead || t.dist > 55f || !t.ped.Exists() || t.ped.isDead) continue;
            float cx, cy, s1;
            if (!Project(t.ped.Position, out cx, out cy, out s1)) continue;
            // people who are a threat, and whoever is near the reticle
            float off = (float)Math.Sqrt((cx - 0.5f) * (cx - 0.5f) * aspect * aspect + (cy - 0.5f) * (cy - 0.5f));
            float pd = 9f; { Bone[] bb = { Bone.Head, Bone.Spine3, Bone.Pelvis, Bone.LeftCalf, Bone.RightCalf }; for (int bi = 0; bi < bb.Length; bi++) { Vector3 v = Sub(t.ped.GetBonePosition(bb[bi]), gamePos); float tv = Dot(v, gameDir2); if (tv < 0.3f) continue; float q = Len(Sub(v, new Vector3(gameDir2.X * tv, gameDir2.Y * tv, gameDir2.Z * tv))); if (q < pd) pd = q; } } float near = 1f - Smooth(0.30f, 0.55f, pd); if (near <= 0.01f) continue;      /* only on the person the aim line is on or right beside */
            if (shown++ >= 8) break;
            // the person stands out of the darkened picture
            { float hx, hy, hm; if (Project(t.ped.GetBonePosition(Bone.Spine), out hx, out hy, out hm)) Spr(tGlow, hx, hy, Math.Max(0.05f, 2.3f * hm), 225, 225, 225, (int)(14 * focusT * near)); }
            if (EnemyLight)
            {
                Vector3 c = t.ped.GetBonePosition(Bone.Spine3); Vector3 toCam = Norm(Sub(viewPos, c));
                Function.Call("DRAW_LIGHT_WITH_RANGE", c.X + toCam.X * 0.9f, c.Y + toCam.Y * 0.9f, c.Z + 0.35f, 214, 206, 255, 1.6f * focusT, 3.2f);
            }
            for (int i = 0; i < VB.Length; i++)
            {
                if (!VDraw[i]) continue;
                float sx, sy, m;
                if (!Project(VitalPos(t.ped, i), out sx, out sy, out m)) continue;
                float size = Math.Max(0.012f, VR[i] * 2.3f * m);
                bool aimed = t.key == aimKey && VZ[i] == aimZone;
                int al = (int)((aimed ? 150 : 105) * focusT * pulse * near);
                int cr = VZ[i] == Z_KILL ? 214 : 232, cg = VZ[i] == Z_KILL ? 54 : 196, cb = VZ[i] == Z_KILL ? 54 : 40;
                Spr(tGlow, sx, sy, size * 1.25f, cr, cg, cb, (int)(al * 0.30f));                    // soft halo
                Spr(tGlow, sx, sy, size * 0.55f, cr, cg, cb, Math.Min(255, al));     // bright core
            }
        }
    }

    // ------------------------------------------------------------------ test hook (only with gunplay_test.txt in the game folder)
    void DrawDebug(Ped me)
    {
        foreach (Trk t in live)
        {
            if (t.dead || !t.ped.Exists() || t.dist > 40f) continue;
            float sx, sy, m; Vector3 hp = VitalPos(t.ped, 0);
            if (Project(hp, out sx, out sy, out m)) Rect(sx - 0.002f, sy - 0.002f * aspect, 0.004f, 0.004f * aspect, 0, 255, 0, 255);
            if (now > nextDbgLog - 0.25 && frame % 30 == 0)
            {
                try
                {
                    Pointer vp = typeof(int); Function.Call("GET_GAME_VIEWPORT_ID", vp);
                    Pointer px = typeof(float), py = typeof(float);
                    Function.Call("GET_VIEWPORT_POSITION_OF_COORD", hp.X, hp.Y, hp.Z, (int)vp, px, py);
                    Log("proj head mine " + F(sx) + "," + F(sy) + " native " + F((float)px) + "," + F((float)py) + " fov " + F(viewFov) + " aspect " + F(aspect) + " dist " + F(t.dist));
                }
                catch (Exception ex) { Log("native proj: " + ex.Message); }
            }
        }
    }

    void TestHook()
    {
        string p = Path.Combine(gameDir, "gunplay_test.txt");
        Steer(); if (rtTapEnd > 0 && now > rtTapEnd) { fkRt = 0; rtTapEnd = -1; } if (padTapEnd > 0 && now > padTapEnd) { fkButtons = (ushort)(fkButtons & ~padTapMask); padTapEnd = -1; }  string[] lines; try { using (FileStream fs = new FileStream(p, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete)) using (StreamReader sr = new StreamReader(fs)) lines = sr.ReadToEnd().Split(new char[] { '\n' }, StringSplitOptions.RemoveEmptyEntries); for (int li = 0; li < lines.Length; li++) lines[li] = lines[li].Trim(); } catch { return; }
        Ped me = Player.Character;
        if (testGod && me != null && me.Exists()) { try { Player.WantedLevel = 0; } catch { } } if (testNoHelp) { try { Function.Call("CLEAR_HELP"); } catch { } }
        for (; testLines < lines.Length; testLines++)
        {
            string ln = lines[testLines].Trim(); if (ln.Length == 0) continue;
            string[] a = ln.Split(' ');
            try
            {
                Log("test: " + ln);
                switch (a[0])
                {
                    case "dbg": dbg = a[1] == "1"; break; case "dbgdraw": dbgDraw = a[1] == "1"; break;
                    case "ret": EnableReticle = a[1] == "1"; break; case "lock": LockOn = a[1] == "1"; nextLockSet = 0; break;
                    case "fakeep": lastEp += 10; okSince = -1; offSince = now; break;      // as if the game had switched episodes under this same script
                    case "stalecam": aimCamOn = false; aimCam = CamHandle("GET_GAME_CAM"); Log("test: aim camera set to the game's own " + aimCam); break;
                    case "aim": testAim = a[1] == "1"; Function.Call("SET_PLAYER_FORCED_AIM", Player, testAim); break;
                    case "fire":       // one shot along the aim line, as the player
                        {
                            Vector3 tgt = Add(gamePos, gameDir2, 60f);
                            Function.Call("FIRE_PED_WEAPON", me, tgt.X, tgt.Y, tgt.Z);     // the clip drops by one: the frame loop takes it from there
                        } break;
                    case "sky": Log("sky: head open " + OpenAbove(me.GetBonePosition(Bone.Head)) + " backOk " + F(backOk) + " dolly " + F(dolly)); break;
                    case "god": testGod = true; me.Invincible = true; Function.Call("SET_MAX_WANTED_LEVEL", 0); break;
                    case "tp": me.Position = new Vector3(Fl(a[1]), Fl(a[2]), Fl(a[3])); if (a.Length > 4) me.Heading = Fl(a[4]); break;
                    case "tpxy": Player.TeleportTo(Fl(a[1]), Fl(a[2])); break;
                    case "face": me.Heading = Fl(a[1]); Function.Call("SET_CAM_BEHIND_PED", me); break;
                    case "time": World.CurrentDayTime = new TimeSpan(int.Parse(a[1]), 0, 0); break;
                    case "weather": World.Weather = (Weather)int.Parse(a[1]); break;
                    case "gun":
                        {
                            GTA.value.Weapon w = a[1] == "shotgun" ? me.Weapons.BasicShotgun : a[1] == "m4" ? me.Weapons.AssaultRifle_M4 : a[1] == "uzi" ? me.Weapons.Uzi : a[1] == "deagle" ? me.Weapons.DesertEagle : me.Weapons.Glock;
                            w.Ammo = 400; PickWeapon(me, (int)w.Type);      // as the wheel does it (Select() forces it into the hand)
                        } break;
                    case "enemy":      // enemy <metres ahead> <side metres> [fight|aim|idle]
                        {
                            Vector3 f = gameDir2; f.Z = 0f; f = Norm(f); Vector3 r = new Vector3(f.Y, -f.X, 0f);
                            Vector3 pos = Add(Add(me.Position, f, Fl(a[1])), r, Fl(a[2]));
                            Ped e = World.CreatePed(pos);
                            if (e == null || !e.Exists()) { Log("no ped"); break; }
                            testPeds.Add(e);
                            e.Heading = me.Heading + 180f;
                            e.Weapons.Glock.Ammo = 999; e.Weapons.Glock.Select();
                            string mode = a.Length > 3 ? a[3] : "aim";
                            if (mode == "fight") e.Task.FightAgainst(me);
                            else if (mode == "aim") { e.BlockPermanentEvents = true; e.Task.AimAt(me, 600000); }
                            else { e.BlockPermanentEvents = true; e.Task.StandStill(600000); }
                            Log("enemy at " + F(pos.X) + "," + F(pos.Y) + "," + F(pos.Z));
                        } break;
                    case "enemyray":   // enemyray <metres> [aim|idle] : a man standing exactly on the aim line
                        {
                            Vector3 pos = Add(gamePos, gameDir2, Fl(a[1])); float rayZ = pos.Z; pos.Z = me.Position.Z;
                            Ped e = World.CreatePed(pos);
                            if (e == null || !e.Exists()) { Log("no ped"); break; }
                            testPeds.Add(e);
                            e.Heading = me.Heading + 180f;
                            e.Weapons.Glock.Ammo = 999; e.Weapons.Glock.Select();
                            e.BlockPermanentEvents = true;
                            if (a.Length > 2 && a[2] == "idle") e.Task.StandStill(600000); else e.Task.AimAt(me, 600000);
                            Log("enemy on the ray at " + F(pos.X) + "," + F(pos.Y) + "," + F(pos.Z) + " ray height above his origin " + F(rayZ - e.Position.Z));
                        } break;
                    case "clear": foreach (Ped e in testPeds) { try { if (e.Exists()) e.Delete(); } catch { } } testPeds.Clear(); break;
                    case "focus": if (a[1] == "1") { focus = true; focusAimLost = -1; focusOnAt = now; meter = Math.Max(meter, a.Length > 2 ? Fl(a[2]) : 1f); } else EndFocus(); break;
                    case "meter": meter = Fl(a[1]); break; case "nohelp": testNoHelp = a.Length < 2 || a[1] == "1"; break;      /* filming: the game's tutorial boxes off */
                    case "light": EnemyLight = a[1] == "1"; break;
                    case "set": SetField(a[1], Fl(a[2])); break;
                    case "hitmark": hitMarkAt = now; hitMarkKind = int.Parse(a[1]); break;
                    case "wheel": if (a[1] == "1") { testWheel = true; wkDownAt = now - 1.0; } else testWheel = false; break;   // held / released like the button
                    case "wsel": wheelSel = int.Parse(a[1]); wvx = WX[wheelSel] * 3f; wvy = WY[wheelSel] * 3f; break;
                    case "fonts": fontPage = a[1] == "1"; break; case "glyphs": glyphFont = int.Parse(a[1]); break;
                    case "icons": iconPage = int.Parse(a[1]); break;
                    case "camlog": camLog = a[1] == "1"; break;
                    case "kick": ShotKick = a[1] == "1"; break;
                    case "comps": { string o = "comps:"; for (int q = 0; q < 11; q++) { int nd = -1, cd = -1, ct = -1; try { nd = Function.Call<int>("GET_NUMBER_OF_CHAR_DRAWABLE_VARIATIONS", me, q); cd = Function.Call<int>("GET_CHAR_DRAWABLE_VARIATION", me, q); ct = Function.Call<int>("GET_CHAR_TEXTURE_VARIATION", me, q); } catch { } o += " " + q + ":" + cd + "/" + nd + "t" + ct; } Log(o); } break;
                    case "comp": { bool ok = false; try { ok = Function.Call<bool>("IS_CHAR_COMPONENT_VARIATION_VALID", me, int.Parse(a[1]), int.Parse(a[2]), a.Length > 3 ? int.Parse(a[3]) : 0); } catch { } Log("comp " + a[1] + " " + a[2] + " valid " + ok); Function.Call("SET_CHAR_COMPONENT_VARIATION", me, int.Parse(a[1]), int.Parse(a[2]), a.Length > 3 ? int.Parse(a[3]) : 0); } break;
                    case "giveep": Function.Call("GIVE_WEAPON_TO_CHAR", me, int.Parse(a[1]), a.Length > 2 ? int.Parse(a[2]) : 300, false); break;      // (test: any weapon type, e.g. the episodes' ones)
                    case "gunt": PickWeapon(me, int.Parse(a[1])); break;
                    case "ep": epForce = int.Parse(a[1]); break;                       // (test: draw the wheel as in episode 1 / 2; -1 = the real one)
                    case "wfake": wfake.Clear(); for (int q = 1; q + 1 < a.Length; q += 2) wfake[int.Parse(a[q])] = int.Parse(a[q + 1]); break;      // (test: wfake <slot> <type> ... | wfake = none)
                    case "trace": trace = int.Parse(a[1]); break; case "steer": if (a.Length > 1 && a[1] == "off") { steerPed = null; fkRx = 0; fkRy = 0; } else { steerBone = a.Length > 1 && a[1] == "heart" ? Bone.Spine3 : a.Length > 1 && a[1] == "arm" ? Bone.RightForearm : a.Length > 1 && a[1] == "leg" ? Bone.RightCalf : Bone.Head; steerPed = testPeds.Count > 0 ? testPeds[testPeds.Count - 1] : null; steerCheck = now + 0.5; steerEx = 9f; steerEy = 9f; FakePadOn(); Log("steer on " + (steerPed != null)); } break; case "car": { Vehicle v = World.CreateVehicle(new Model("ADMIRAL"), Add(me.Position, me.Direction, 4f)); if (v != null && v.Exists()) { me.WarpIntoVehicle(v, VehicleSeat.Driver); testCar = v; Log("in a car"); } } break; case "out": if (testCar != null && testCar.Exists()) { me.Position = Add(testCar.Position, new Vector3(0f, 0f, 1f), 2.5f); testCar.Delete(); testCar = null; } break;
                    case "mcam": mcam = a[1] == "1"; break;
                    case "swapmode": swapMode = int.Parse(a[1]); break;
                    case "rttap": fkRt = 255; rtTapEnd = now + (a.Length > 1 ? int.Parse(a[1]) : 90) / 1000.0; break;      /* one pull of the right trigger */ case "padtap": padTapMask = (ushort)int.Parse(a[1], NumberStyles.HexNumber); fkButtons |= padTapMask; padTapEnd = now + int.Parse(a[2]) / 1000.0; FakePadOn(); break;      case "pad":        // pad <buttons hex> [lt] [rt] [rx] [ry]   |   pad off      (the synthetic controller)
                        if (a[1] == "off") FakePadOff();
                        else
                        {
                            fkButtons = (ushort)int.Parse(a[1], NumberStyles.HexNumber); fkLt = a.Length > 2 ? byte.Parse(a[2]) : (byte)0; fkRt = a.Length > 3 ? byte.Parse(a[3]) : (byte)0;
                            fkRx = a.Length > 4 ? (short)(Fl(a[4]) * 32767f) : (short)0; fkRy = a.Length > 5 ? (short)(Fl(a[5]) * 32767f) : (short)0; fkLy = a.Length > 6 ? (short)(Fl(a[6]) * 32767f) : (short)0;
                            FakePadOn();
                        }
                        break;
                    case "tab": wheelTab = int.Parse(a[1]); wheelSel = -1; wvx = wvy = 0f; break;
                    case "use": UseItem(me, int.Parse(a[1])); break;
                    case "torch": torchOn = a[1] == "1"; break;
                    case "kits": armourKits = int.Parse(a[1]); medKits = int.Parse(a[2]); break;
                    case "hurt": Function.Call("SET_CHAR_HEALTH", me, 140); break;
                    case "wfont": WheelFont = int.Parse(a[1]); break;
                    case "giveall":
                        me.Weapons.Glock.Ammo = 400; me.Weapons.BasicShotgun.Ammo = 60; me.Weapons.MP5.Ammo = 300; me.Weapons.AssaultRifle_M4.Ammo = 300;
                        me.Weapons.BasicSniperRifle.Ammo = 30; me.Weapons.RocketLauncher.Ammo = 5; me.Weapons.Grenades.Ammo = 8; me.Weapons.BaseballBat.Ammo = 1;
                        break;
                    case "incap":      // incap arm|leg : what a Focus limb shot does to the nearest living person
                        {
                            Trk best = null; foreach (Trk t in live) if (!t.dead && !t.incap && t.ped.Exists() && !t.ped.isDead && (best == null || t.dist < best.dist)) best = t;
                            if (best != null) Incapacitate(best, me, a[1] == "leg");
                        } break;
                    case "killcam":
                        {
                            Trk best = null; foreach (Trk t in live) if (!t.dead && t.ped.Exists() && (best == null || t.dist < best.dist)) best = t;
                            if (best != null) { lastKillCam = -99; StartKillCam(best.ped, me); Function.Call("SET_CHAR_HEALTH", best.ped, 0); best.dead = true; }
                        } break;
                    case "mir": mirMode = int.Parse(a[1]); break; case "mirdbg": mirDbg = int.Parse(a[1]); break; case "borders": Function.Call("SET_WIDESCREEN_BORDERS", a[1] == "1"); break;
                    case "pos": Log("pos " + F(me.Position.X) + "," + F(me.Position.Y) + "," + F(me.Position.Z) + " heading " + F(me.Heading)); break;
                }
            }
            catch (Exception ex) { Log("test '" + ln + "': " + ex.Message); }
        }
    }
    static float Fl(string s) { return float.Parse(s, CultureInfo.InvariantCulture); } void Gore(Ped p, int bone, int zone) { try { int b = bone > 0 ? bone : (int)(zone == Z_KILL ? Bone.Head : zone == Z_ARM ? Bone.RightForearm : Bone.RightCalf); float s = zone == Z_KILL ? 1.4f : 1.0f; Vector3 rb = p.GetBonePosition(zone == Z_KILL ? Bone.Spine3 : zone == Z_ARM ? Bone.RightForearm : Bone.RightCalf); Vector3 hp = Add(gamePos, gameDir2, Dot(Sub(rb, gamePos), gameDir2) - 0.06f);      /* on the aim line at his depth: under the reticle */ int zb = (int)(zone == Z_KILL ? (bone == (int)Bone.Head || bone == (int)Bone.Neck ? Bone.Head : Bone.Spine3) : zone == Z_ARM ? Bone.RightForearm : Bone.RightCalf);      /* on the body, at the spot the reticle was on (the world-position effect did not draw) */ Function.Call("TRIGGER_PTFX_ON_PED_BONE", "blood_gun_entry_arterial", p, 0.0f, 0.0f, 0.0f, 0.0f, 0.0f, 0.0f, zb, s); if (zone == Z_KILL) Function.Call("TRIGGER_PTFX_ON_PED_BONE", "blood_sniper_entry", p, 0.0f, 0.0f, 0.0f, 0.0f, 0.0f, 0.0f, zb, s); Function.Call("SET_CHAR_BLEEDING", p, true); if (dbg) Log("gore bone " + b + " zone " + zone); } catch (Exception ex) { Log("gore: " + ex.Message); } } void Steer() { if (steerPed == null) return; if (!steerPed.Exists() || steerPed.isDead) { steerPed = null; fkRx = 0; fkRy = 0; return; } Vector3 hd = steerPed.GetBonePosition(steerBone); if (steerBone == Bone.Head) hd.Z += 0.07f; Vector3 d = Norm(Sub(hd, gamePos)); Vector3 r = Norm(new Vector3(gameDir2.Y, -gameDir2.X, 0f)); float ex = Dot(d, r), ey = d.Z - gameDir2.Z; float kx = Math.Abs(ex) < 0.004f ? 0f : Math.Sign(ex) * Math.Min(0.75f, 0.30f + Math.Abs(ex) * 6f), ky = Math.Abs(ey) < 0.004f ? 0f : Math.Sign(ey) * Math.Min(0.75f, 0.30f + Math.Abs(ey) * 6f); fkRx = (short)(kx * steerSx * 32767f); fkRy = (short)(ky * steerSy * 32767f); if (now > steerCheck) { if (Math.Abs(ex) > steerEx + 0.002f) steerSx = -steerSx; if (Math.Abs(ey) > steerEy + 0.002f) steerSy = -steerSy; steerEx = Math.Abs(ex); steerEy = Math.Abs(ey); steerCheck = now + 0.5; if (dbg) Log("steer ex " + F(ex) + " ey " + F(ey) + " zone " + aimZone); } }
    void SetField(string k, float v)
    {
        switch (k)
        {
            case "keepbehind": KeepBehind = v; break; case "aimdolly": AimDolly = v; break; case "rifledolly": RifleDolly = v; break; case "focusdolly": FocusDolly = v; break;
            case "aimfov": AimFov = v; break; case "focusfov": FocusFov = v; break; case "focusspeed": FocusScale = v; break;
            case "reticlescale": ReticleScale = v; break; case "wtext": WheelText = v; break; case "torchrange": TorchRange = v; break; case "torchpower": TorchPower = v; break; case "wtextup": WheelTextUp = v; break;
        }
    }
}
