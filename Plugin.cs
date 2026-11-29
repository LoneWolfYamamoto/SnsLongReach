// SnsLongReach 1.0.0: makes the main player's Sword & Shield attack hitboxes bigger (about twice the reach by default).
//
// Where the hitbox shapes live (layouts from SharpPluginLoader 2.0's source, exe build 421810):
//   collision component (player or weapon +0x6A8, cpObjCollision) -> +0xD0 x8 rObjCollision (path +0x0C, "wp01")
//     +0xA8 rCollIndex: entries of 0x48 bytes at *(+0xA8), count +0xB0; entry +0x10 node index, +0x20 attack param index
//     +0xB0 rCollNode: MtArray at +0xB0 (count +0xB8, data +0xC8) of cCollNode*; node +0x08 -> rCollGeom
//       rCollGeom: MtArray at +0xA8 (count +0xB0, data +0xC0) of cCollGeom*
//         cCollGeom: +0x08 shape (0 sphere, 1 capsule, 2 obb), +0x10/+0x12 joints, +0x18 radius,
//                    +0x30 offset 0 (xyz), +0x40 offset 1 (xyz), +0x50 extent (xyz)
//     +0xB8 attack param resource: MtArray at +0xB0 (count +0xB8, data +0xC8) of cAttackParamPl*
// The offsets of a geometry are measured from its joint (on the weapon object for SnS), so scaling the offsets moves
// the ends of a capsule further out along the blade (longer reach) and scaling the radius makes it thicker.
// Only geometries of nodes that an index entry links to a player attack (cAttackParamPl) are changed.
// The collision data (wp01) is one resource shared by every Sword & Shield hunter in the game, so on this PC the
// hitboxes of other Sword & Shield hunters use the changed shapes too.
//
// Safety: every read and write of game memory goes through ReadProcessMemory / WriteProcessMemory on the own process,
// which return false instead of crashing when an address is wrong. Every object on the way is checked by type name
// (DTI), and the type lookup is only called after the object's vtable was checked to be inside the game's exe.
// Nothing at all is done when the exe is not build 421810 (PE timestamp 0x66D13CB6). The game data is reloaded from
// the files, so nothing stays changed after the game is closed; the values this plugin changed are written back when
// Enabled is turned off, when the main player stops holding Sword & Shield, when SoloOnly finds another hunter, and when
// the plugin is unloaded, but only while the entry still holds exactly the values this plugin wrote and still sits in
// the same place of its rCollGeom.
//
// SoloOnly (default false): when true, the shapes are only changed while no other hunter is in your stage and the quest session
// has at most one member (the same check as SlingerAutoLoad, reads only, every 0.25 s). One "not solo" reading writes
// every changed shape back at once (RestoreAll, the same write-back as for a scale change); "solo" must then be read
// for 2 s without a break before the next scan scales the loaded values again, so readings that change back and forth
// cannot rescale at every check. No reading is taken while there is no main player; a pause of more than 1 s between
// readings (a loading screen) also counts as "not solo", so after every load the shapes are written back and changed
// again only after 2 s of solo readings.
//
// Scale and RadiusScale can be changed while the game runs (for example from the optional menu mod ModMenu, F5). When
// the clamped value differs from the one in use and has stayed the same for ScaleSettleSeconds (so dragging a slider
// does not write every frame), every shape this plugin changed is written back to its loaded values (RestoreAll), the
// new values are taken, and the next scan (started at once) scales the LOADED values again; an already scaled value is
// never scaled. A shape whose write-back failed but which still holds exactly the values of a scale used earlier in
// this session is also rescaled from its loaded values (or set back to them when the new scale is 1); anything else is
// left as it is. While nothing has been scaled yet in this session (for example ModMenu re-applies a saved value before
// the first player exists), a changed value is taken at once, with no wait and nothing to write back, so the first scan
// already uses it. The check also runs while there is no player.
//
// Optional log (WriteLog, off by default; nothing is created on disk while it is off): a dated file in
// nativePC\plugins\CSharp\SnsLongReach\logs\ with every hitbox shape found and changed, and (LogActiveHitboxes) the
// world-space size of each hitbox when the game turns it on, so the change can be checked in game; each line shows the
// scale in use.
// Note: ModMenu reads the private field _config and the constant Ver by name; keep those names.
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text;
using SharpPluginLoader.Core;
using SharpPluginLoader.Core.Configuration;
using SharpPluginLoader.Core.Entities;

namespace SnsLongReach
{
    public class Config : IConfig
    {
        public string Name { get; set; } = "SnsLongReach";
        // SharpPluginLoader's config-format field. This is not the mod version.
        public string Version { get; set; } = "1";
        // false = changes nothing; values already changed are written back on the next check.
        public bool Enabled { get; set; } = true;
        // Reach: multiplies the offsets of every attack hitbox (how far from the weapon's joint its ends are) and the
        // size of box hitboxes. 2.0 = about twice as far. Allowed 0.25 - 5. Can be changed while the game runs.
        public float Scale { get; set; } = 2.0f;
        // Thickness: multiplies the radius of sphere and capsule hitboxes. Allowed 0.25 - 5. Can be changed while the game runs.
        public float RadiusScale { get; set; } = 2.0f;
        // Collision files whose attack hitboxes are changed: a file counts when its path (lower case) contains one of
        // these. "wp01" = Sword & Shield (wp01, wp01_01, wp01_02).
        public List<string> Files { get; set; } = new() { "wp01" };
        // Only while the main player's equipped weapon is Sword & Shield (otherwise the values are written back).
        public bool OnlySwordAndShield { get; set; } = true;
        // Seconds between checks of the loaded collision data (files are reloaded on quest changes).
        public float ScanSeconds { get; set; } = 0.5f;
        // Write the plugin's own log file (logs\ folder next to the DLL). When false, no log file or folder is created.
        public bool WriteLog { get; set; } = false;
        // Write the world-space size of each hitbox of the main player when the game turns it on (read only). Needs WriteLog.
        public bool LogActiveHitboxes { get; set; } = false;
        // true = only while no other hunter is in your stage and the quest session has at most one member; otherwise the
        // changed shapes are written back, and they are changed again when you are alone again.
        // false (the default) = also in multiplayer; then no solo reading is taken at all.
        public bool SoloOnly { get; set; } = false;
    }

    [StructLayout(LayoutKind.Sequential)]
    public struct V3
    {
        public float X, Y, Z;
        public override string ToString() => $"({X:0.##}, {Y:0.##}, {Z:0.##})";
    }

    // cCollGeom from +0x18 to +0x5C
    [StructLayout(LayoutKind.Explicit, Size = 0x44)]
    public struct GeomBlock
    {
        [FieldOffset(0x00)] public float Radius;                                       // +0x18
        [FieldOffset(0x18)] public float O0X; [FieldOffset(0x1C)] public float O0Y; [FieldOffset(0x20)] public float O0Z; // +0x30
        [FieldOffset(0x28)] public float O1X; [FieldOffset(0x2C)] public float O1Y; [FieldOffset(0x30)] public float O1Z; // +0x40
        [FieldOffset(0x38)] public float EX; [FieldOffset(0x3C)] public float EY; [FieldOffset(0x40)] public float EZ;    // +0x50
    }

    // Decides "solo" from single readings: one "not solo" reading turns it off at once; "solo" must be read without a
    // break for SettleSeconds before it turns on again, so readings that change back and forth cannot switch the plugin
    // on and off at every check. A pause of more than MaxGapSeconds between readings (no player, for example while
    // loading) also turns it off, so after every loading screen solo must be read for SettleSeconds again (the other
    // hunters and the quest session may not be filled in yet at the first readings). Starts off: nothing is done until
    // solo has been read for SettleSeconds.
    internal sealed class SoloGate
    {
        public const double CheckSeconds = 0.25, SettleSeconds = 2.0, MaxGapSeconds = 1.0;
        public const string AfterPause = "waiting after a pause (loading)";
        public bool Solo { get; private set; }
        public string Reason { get; private set; } = "not checked yet";
        // true while it is off only because of a pause (no "not solo" reading since), so the plugins need not log it
        public bool OffForPauseOnly { get; private set; }
        private double _next = double.MinValue, _soloSince = -1, _last = double.NaN;

        // true when a reading is due now (at most every CheckSeconds)
        public bool Due(double now)
        {
            if (now < _next) return false;
            _next = now + CheckSeconds;
            return true;
        }

        // reason: null when this reading says solo, otherwise why not. Returns true when Solo changed, and also when a
        // gate that was off only because of a pause gets a real "not solo" reading (so the plugins can log it).
        public bool Feed(double now, string reason)
        {
            bool changed = false;
            if (!double.IsNaN(_last) && now - _last > MaxGapSeconds)
            {
                _soloSince = -1;
                if (Solo)
                {
                    Solo = false;
                    Reason = AfterPause;
                    OffForPauseOnly = true;
                    changed = true;
                }
            }
            _last = now;
            if (reason != null)
            {
                _soloSince = -1;
                Reason = reason;
                bool wasPauseOnly = OffForPauseOnly;
                OffForPauseOnly = false;
                if (!Solo) return changed || wasPauseOnly;
                Solo = false;
                return true;
            }
            if (Solo) return false;
            if (_soloSince < 0) _soloSince = now;
            if (now - _soloSince < SettleSeconds) return changed;
            Solo = true;
            Reason = null;
            return true;
        }
    }

    public unsafe class Plugin : IPlugin
    {
        public string Name => "SnsLongReach";
        public string Author => "LoneWolfYamamoto";
        private const string Ver = "1.0.0";
        private const uint Build421810 = 0x66D13CB6;

        private Config _config;
        private bool _memOk;
        private float _scale = 1f, _rscale = 1f;          // the scales in use (what the shapes were scaled with)
        // a changed Scale / RadiusScale is taken only after it has stayed the same this long
        private const double ScaleSettleSeconds = 0.3;
        private float _wantScale = 1f, _wantRScale = 1f;  // the last clamped config values seen
        private double _wantSince;                        // when they were last different from the values before
        // every (scale, radius scale) pair used in this session, to recognise shapes still holding an older scaling
        private readonly List<(float s, float r)> _usedScales = new();
        private readonly Stopwatch _clock = Stopwatch.StartNew();
        private double Now => _clock.Elapsed.TotalSeconds;

        // ---------- safe memory access ----------
        [DllImport("kernel32.dll", SetLastError = false)]
        private static extern bool ReadProcessMemory(IntPtr process, IntPtr address, void* buffer, nint size, out nint done);
        [DllImport("kernel32.dll", SetLastError = false)]
        private static extern bool WriteProcessMemory(IntPtr process, IntPtr address, void* buffer, nint size, out nint done);
        private static readonly IntPtr Self = new(-1); // GetCurrentProcess() pseudo handle

        private static bool Plausible(long p) => p >= 0x10000 && p < 0x7FFF_FFFF_0000 && (p & 7) == 0;

        private static bool TryRead<T>(long address, out T value) where T : unmanaged
        {
            value = default;
            if (address < 0x10000 || address >= 0x7FFF_FFFF_0000) return false;
            T v;
            if (!ReadProcessMemory(Self, new IntPtr(address), &v, sizeof(T), out var n) || n != sizeof(T)) return false;
            value = v;
            return true;
        }

        private static bool TryPtr(long address, out long p) => TryRead(address, out p) && Plausible(p);

        // Never writes into the exe image (WriteProcessMemory would silently change a read-only page there).
        private bool TryWrite<T>(long address, T v) where T : unmanaged
        {
            if (address < 0x10000 || address >= 0x7FFF_FFFF_0000) return false;
            if (_exeLo == 0 || (address + sizeof(T) > _exeLo && address < _exeHi)) return false;
            return WriteProcessMemory(Self, new IntPtr(address), &v, sizeof(T), out var n) && n == sizeof(T);
        }

        private static string ReadAscii(long address, int max = 96)
        {
            var bytes = new byte[max];
            fixed (byte* b = bytes)
            {
                if (!ReadProcessMemory(Self, new IntPtr(address), b, max, out var n) || n <= 0) return null;
            }
            int len = Array.IndexOf(bytes, (byte)0);
            if (len < 0) len = max;
            for (int i = 0; i < len; i++) if (bytes[i] < 0x20 || bytes[i] > 0x7E) return null;
            return Encoding.ASCII.GetString(bytes, 0, len);
        }

        private long _exeLo, _exeHi;
        private string _gameRoot;

        private uint ReadTimestamp()
        {
            if (_exeLo == 0) return 0;
            if (TryRead(_exeLo + 0x3C, out int lfanew) && lfanew > 0 && lfanew < 0x1000 && TryRead(_exeLo + lfanew + 8, out uint ts)) return ts;
            return 0;
        }

        private void InitExeRange()
        {
            try
            {
                var exe = Process.GetCurrentProcess().MainModule;
                _gameRoot = exe?.FileName != null ? Path.GetDirectoryName(exe.FileName) : Environment.CurrentDirectory;
                if (exe != null) { _exeLo = exe.BaseAddress.ToInt64(); _exeHi = _exeLo + exe.ModuleMemorySize; }
            }
            catch (Exception e)
            {
                _gameRoot = Environment.CurrentDirectory;
                Log.Warn($"[SnsLongReach] could not read the game module range: {e.Message}");
            }
        }

        // ---------- log ----------
        private StreamWriter _w;
        private string _logPath;
        private bool _logTried;
        private int _logLines;
        private readonly object _logLock = new();

        private void OpenLog()
        {
            _logTried = true;
            try
            {
                var dir = Path.Combine(_gameRoot ?? Environment.CurrentDirectory, "nativePC", "plugins", "CSharp", "SnsLongReach", "logs");
                Directory.CreateDirectory(dir);
                _logPath = Path.Combine(dir, $"SnsLongReach_{DateTime.Now:yyyy-MM-dd_HHmmss}.log");
                var fs = new FileStream(_logPath, FileMode.Append, FileAccess.Write, FileShare.ReadWrite);
                _w = new StreamWriter(fs, new UTF8Encoding(false)) { AutoFlush = true };
            }
            catch (Exception e)
            {
                _w = null;
                Log.Warn($"[SnsLongReach] could not open its own log file: {e.Message}");
            }
        }

        private bool Logging => _config != null && _config.WriteLog;

        private void Write(string s)
        {
            if (!Logging) return;
            lock (_logLock)
            {
                if (_logLines > 20000) return; // keeps a long session's file small
                if (_w == null && !_logTried) OpenLog();
                try { _w?.WriteLine($"{DateTime.Now:HH:mm:ss.fff} {s}"); _logLines++; } catch { }
            }
        }

        private bool _warnedUpdate;

        private static void WarnOnce(ref bool warned, string s)
        {
            if (warned) return;
            warned = true;
            try { Log.Warn($"[SnsLongReach] {s} (further errors of this kind are only written to the plugin's own log)"); } catch { }
        }

        private static float Clamp(float v)
        {
            if (float.IsNaN(v) || float.IsInfinity(v)) return 1f;
            return Math.Min(5f, Math.Max(0.25f, v));
        }

        public PluginData Initialize() => new PluginData();

        public void OnLoad()
        {
            try
            {
                InitExeRange();
                try
                {
                    _config = ConfigManager.GetConfig<Config>(this);
                    ConfigManager.SaveConfig<Config>(this); // writes the file with defaults on first run
                }
                catch (Exception e)
                {
                    Log.Warn($"[SnsLongReach] could not read the config, using defaults: {e.Message}");
                    _config = new Config();
                }
                _files = (_config.Files ?? new()).Where(f => !string.IsNullOrWhiteSpace(f)).Select(f => f.Trim().ToLowerInvariant()).ToList();
                if (float.IsNaN(_config.ScanSeconds) || _config.ScanSeconds < 0.1f) _config.ScanSeconds = 0.1f;
                if (_config.ScanSeconds > 10f) _config.ScanSeconds = 10f;
                _scale = Clamp(_config.Scale);
                _rscale = Clamp(_config.RadiusScale);
                _wantScale = _scale;
                _wantRScale = _rscale;
                _wantSince = Now;
                uint stamp = ReadTimestamp();
                _memOk = stamp == Build421810;
                var msg = $"loaded {Ver}: enabled={_config.Enabled}, scale={_scale:0.###}, radius scale={_rscale:0.###}, files={string.Join(",", _files)}, " +
                          $"only SnS={_config.OnlySwordAndShield}, solo only={_config.SoloOnly}, scan every {_config.ScanSeconds:0.##}s, write log={_config.WriteLog}, " +
                          $"log active hitboxes={_config.LogActiveHitboxes}, timestamp=0x{stamp:X8} ({(_memOk ? "421810, on" : "NOT 421810, OFF")}), " +
                          $"exe 0x{_exeLo:X}-0x{_exeHi:X}";
                Write(msg);
                Log.Info("[SnsLongReach] " + msg + (_logPath != null ? $", log file={_logPath}" : ""));
            }
            catch (Exception e)
            {
                _memOk = false; // a failed start leaves the plugin switched off
                try { Log.Warn($"[SnsLongReach] start failed, the plugin stays off: {e.GetType().Name}: {e.Message}"); } catch { }
            }
        }

        public void OnUnload()
        {
            _stopping = true; // OnUpdate does nothing from here on
            try { if (_memOk) lock (_stateLock) RestoreAll("unload"); }
            catch (Exception e) { try { Log.Warn($"[SnsLongReach] restore on unload failed: {e.Message}"); } catch { } }
            try { Write($"summary (unload): changed {_nChanged} hitbox shapes, wrote back {_nRestored}, scans {_nScans}"); } catch { }
            lock (_logLock) { try { _w?.Dispose(); } catch { } _w = null; }
        }

        // ---------- state ----------
        private List<string> _files = new();
        private double _nextScan;
        private int _nScans, _nChanged, _nRestored;
        private readonly Dictionary<long, string> _dtiName = new(); // vtable -> type name
        private readonly HashSet<long> _resSeen = new();            // rObjCollision resources already logged

        private volatile bool _stopping;
        private readonly object _stateLock = new();

        // The values as the game loaded them, per hitbox (file path | node | slot). Recorded the first time a hitbox
        // is seen (the game always loads the file's own values), so a hitbox that already holds the scaled values is
        // never scaled a second time, whatever happened to the records below.
        private readonly Dictionary<string, float[]> _known = new();
        // Attack nodes per collision file, kept while the file's arrays stay the same.
        private readonly Dictionary<long, (long key, HashSet<int> nodes, uint alen, int atk, int idx)> _attackNodeCache = new();

        private sealed class Rec
        {
            public long Res;      // the rCollGeom that holds it
            public long ResVt;    // that rCollGeom's vtable (checked without calling the game)
            public int Slot;      // its place in that rCollGeom's array
            public long Vt;
            public byte Shape;
            public short J0, J1;
            public float[] Orig;  // radius, offset 0 xyz, offset 1 xyz, extent xyz as found
            public float[] Done;  // the same after scaling (what this plugin wrote)
            public string Where;
        }
        private readonly Dictionary<long, Rec> _recs = new();         // cCollGeom -> what was changed

        private static bool IsSns(Player p)
        {
            try { return p != null && p.CurrentWeaponType == WeaponType.SwordAndShield; } catch { return false; }
        }

        public void OnUpdate(float dt)
        {
            if (_config == null || !_memOk || _stopping) return;
            lock (_stateLock)
            try
            {
                if (_stopping) return;
                double now = Now;
                CheckScaleChange(now); // also while there is no player yet, so a value set early is in use for the first scan
                var main = Player.MainPlayer;
                if (main == null) return; // no solo reading without a player; the next reading after a pause turns solo off
                bool sns = IsSns(main);
                if (UpdateSolo(main, now)) _nextScan = now; // the solo state changed: write back or scale again in this frame
                bool soloOk = !_config.SoloOnly || _solo.Solo;
                bool active = _config.Enabled && (!_config.OnlySwordAndShield || sns) && soloOk;
                if (now >= _nextScan)
                {
                    _nextScan = now + _config.ScanSeconds;
                    if (active) Scan(main);
                    else if (_recs.Count > 0)
                        RestoreAll(!_config.Enabled ? "Enabled=false" : !soloOk ? $"not solo: {_solo.Reason}" : "not holding Sword & Shield");
                }
                if (Logging && _config.LogActiveHitboxes && sns) WatchActive(main);
            }
            catch (Exception e)
            {
                Write($"update error: {e.GetType().Name}: {e.Message}");
                WarnOnce(ref _warnedUpdate, $"update error: {e.GetType().Name}: {e.Message}");
            }
        }

        // ---------- SoloOnly: is another hunter here? (reads only) ----------
        // offsets from the start of the exe (build 421810) of the pointers to the game's player manager (sPlayer) and to
        // its network object (the quest session)
        private const long RvaPlayerMgr = 0x500ECA0, RvaNet = 0x51C46B8;
        private readonly SoloGate _solo = new();
        private int _soloLogs;

        private static bool TryReadBytes(long address, byte[] buf, int len)
        {
            if (address < 0x10000 || address >= 0x7FFF_FFFF_0000 || len <= 0 || len > buf.Length) return false;
            fixed (byte* p = buf) return ReadProcessMemory(Self, new IntPtr(address), p, len, out var n) && n == len;
        }

        private static long Ptr(long address) => TryRead(address, out long v) && Plausible(v) ? v : 0;
        private static byte U8(long address, byte fallback = 0xFF) => TryRead(address, out byte v) ? v : fallback;

        // null when no other hunter is in the stage and the quest session has at most one member, otherwise why not.
        // exe = start of the game's exe, pl = the main player's object.
        internal static string NotSoloReason(long exe, long pl)
        {
            long sp = Ptr(exe + RvaPlayerMgr);
            if (sp == 0) return "player list not readable";
            // the player manager's 24 hunter slots: another active hunter object means another hunter in this stage
            for (int i = 0; i < 24; i++)
            {
                long p = Ptr(sp + 0x58 + i * 0x740L);
                if (p != 0 && p != pl && (U8(p + 0xC, 0) & 0xE) != 0) return "another hunter in the stage";
            }
            // the quest session (only while one is open): 16 member entries of 0x130 bytes, first byte != 0 when in use
            long net = Ptr(exe + RvaNet);
            long s0 = net != 0 ? Ptr(net + 0x258) : 0;
            long db0 = s0 != 0 ? Ptr(s0 + 0x10) : 0;
            if (db0 != 0 && (U8(db0 + 0xBFF0, 0) & 1) != 0)
            {
                var flags = new byte[16 * 0x130];
                if (!TryReadBytes(db0 + 0x66D0, flags, flags.Length)) return "quest session not readable";
                int members = 0;
                for (int i = 0; i < 16; i++) if (flags[i * 0x130] != 0) members++;
                if (members > 1) return $"{members} members in the quest session";
            }
            return null;
        }

        // Takes a solo reading at most every SoloGate.CheckSeconds while SoloOnly is on. Called inside _stateLock with the
        // main player present. Returns true when the solo state changed (towards solo at most once every
        // SoloGate.SettleSeconds; only the first changes go to the SharpPluginLoader log).
        private bool UpdateSolo(Player main, double now)
        {
            if (!_config.SoloOnly || !_solo.Due(now)) return false;
            string why;
            try { why = NotSoloReason(_exeLo, main.Instance.ToInt64()); }
            catch (Exception e) { why = "solo check failed: " + e.GetType().Name; }
            if (!_solo.Feed(now, why)) return false;
            var msg = _solo.Solo ? "solo: hitbox shapes may be changed again"
                                 : $"not solo ({_solo.Reason}): changed hitbox shapes are written back";
            Write(msg);
            // the routine pause after a loading screen (and the "solo" after it) only goes to the plugin's own log
            if (!_solo.OffForPauseOnly && _soloLogs < 20)
            {
                _soloLogs++;
                try { Log.Info("[SnsLongReach] " + msg + (_soloLogs == 20 ? " (further changes are not logged here)" : "")); } catch { }
            }
            return true;
        }

        // Scale / RadiusScale changed at run time (ModMenu's sliders write _config directly). Called inside _stateLock.
        private void CheckScaleChange(double now)
        {
            float ws = Clamp(_config.Scale), wr = Clamp(_config.RadiusScale);
            // nothing has been scaled in this session yet: there is nothing to write back, so a new value is taken at once
            bool nothingWritten = _recs.Count == 0 && _usedScales.Count == 0;
            if (ws != _wantScale || wr != _wantRScale)
            {
                // still moving (a slider being dragged): wait until it has stayed the same for a while
                _wantScale = ws;
                _wantRScale = wr;
                _wantSince = now;
                if (!nothingWritten) return;
            }
            if (ws == _scale && wr == _rscale) return;
            if (nothingWritten)
            {
                Write($"scale taken before any shape was changed: scale {_scale:0.###} -> {ws:0.###}, radius scale {_rscale:0.###} -> {wr:0.###}");
                _scale = ws;
                _rscale = wr;
                return;
            }
            if (now - _wantSince < ScaleSettleSeconds) return;

            float os = _scale, or = _rscale;
            // back to the loaded values first, so the new scale is applied to the loaded values, never to scaled ones
            RestoreAll($"scale changed from {os:0.###}/{or:0.###} to {ws:0.###}/{wr:0.###}");
            _scale = ws;
            _rscale = wr;
            _nextScan = now; // the next scan (this frame) applies the new scale while the scale is active
            var msg = $"scale changed while running: scale {os:0.###} -> {ws:0.###}, radius scale {or:0.###} -> {wr:0.###}";
            Write(msg);
            try { Log.Info("[SnsLongReach] " + msg); } catch { }
        }

        private string TypeName(long obj)
        {
            if (!TryRead(obj, out long vt) || vt < _exeLo || vt >= _exeHi) return null;
            if (_dtiName.TryGetValue(vt, out var n)) return n;
            // the type lookup calls virtual function 4 (GetDti): slots 0-4 of the vtable must point into the exe too.
            // Only these five: small classes such as cAttackParamPl have short vtables, and checking more slots would
            // reject every one of them.
            for (int k = 0; k <= 4; k++)
                if (!TryRead(vt + k * 8L, out long fn) || fn < _exeLo || fn >= _exeHi) return null;
            try { n = new MtObject(new IntPtr(obj)).GetDti()?.Name; } catch { n = null; }
            _dtiName[vt] = n ?? "";
            return n;
        }

        private static bool Is(string tn, string end) => tn != null && tn.EndsWith(end, StringComparison.Ordinal);

        private bool IsTarget(string path) => path != null && _files.Any(f => path.ToLowerInvariant().Contains(f));

        private List<(string who, long comp)> Components(Player main)
        {
            var comps = new List<(string, long)>();
            if (!TryPtr(main.Instance.ToInt64() + 0x6A8, out var pc)) pc = 0;
            if (pc != 0) comps.Add(("player", pc));
            long weapon = 0;
            try { weapon = main.CurrentWeapon?.Instance.ToInt64() ?? 0; } catch { }
            if (Plausible(weapon) && TryPtr(weapon + 0x6A8, out var wc) && wc != pc) comps.Add(("weapon", wc));
            return comps;
        }

        // ---------- the hitbox values ----------
        private static bool ReadVals(long g, out float[] v)
        {
            v = null;
            if (!TryRead(g + 0x18, out GeomBlock k)) return false; // one read of +0x18 .. +0x5C
            float r = k.Radius;
            var x = new[] { r, k.O0X, k.O0Y, k.O0Z, k.O1X, k.O1Y, k.O1Z, k.EX, k.EY, k.EZ };
            foreach (var f in x) if (float.IsNaN(f) || float.IsInfinity(f) || Math.Abs(f) > 100000f) return false;
            if (r < 0f) return false;
            v = x;
            return true;
        }

        private bool WriteVals(long g, float[] v)
        {
            bool ok = TryWrite(g + 0x18, v[0]);
            ok &= TryWrite(g + 0x30, new V3 { X = v[1], Y = v[2], Z = v[3] });
            ok &= TryWrite(g + 0x40, new V3 { X = v[4], Y = v[5], Z = v[6] });
            ok &= TryWrite(g + 0x50, new V3 { X = v[7], Y = v[8], Z = v[9] });
            return ok;
        }

        private float[] Scaled(float[] o) => Scaled(o, _scale, _rscale);

        private static float[] Scaled(float[] o, float scale, float rscale)
        {
            var d = new float[10];
            d[0] = o[0] * rscale;
            for (int i = 1; i < 10; i++) d[i] = o[i] * scale;
            return d;
        }

        // true when cur is exactly what this plugin wrote for these loaded values with a scale used earlier in this
        // session (the same multiplication gives the same floats), but not the loaded values themselves
        private bool OlderScaling(float[] orig, float[] cur)
        {
            if (Same(cur, orig)) return false;
            foreach (var (s, r) in _usedScales)
                if ((s != _scale || r != _rscale) && Same(cur, Scaled(orig, s, r))) return true;
            return false;
        }

        private void NoteUsedScale()
        {
            if (!_usedScales.Contains((_scale, _rscale))) _usedScales.Add((_scale, _rscale));
        }

        private static bool Same(float[] a, float[] b)
        {
            if (a == null || b == null || a.Length != b.Length) return false;
            for (int i = 0; i < a.Length; i++) if (a[i] != b[i]) return false;
            return true;
        }

        private static string Fmt(float[] v) => $"radius {v[0]:0.##}, offset0 ({v[1]:0.##}, {v[2]:0.##}, {v[3]:0.##}), " +
                                              $"offset1 ({v[4]:0.##}, {v[5]:0.##}, {v[6]:0.##}), extent ({v[7]:0.##}, {v[8]:0.##}, {v[9]:0.##})";

        private static string ShapeName(byte s) => s switch { 0 => "sphere", 1 => "capsule", 2 => "obb", _ => $"shape{s}" };

        // ---------- scanning ----------
        private void Scan(Player main)
        {
            _nScans++;
            var seen = new HashSet<long>();
            foreach (var (who, comp) in Components(main))
            {
                for (int i = 0; i < 8; i++)
                {
                    if (!TryPtr(comp + 0xD0 + i * 8, out var res)) continue;
                    var path = ReadAscii(res + 0x0C) ?? "?";
                    if (!IsTarget(path)) continue;
                    bool first = _resSeen.Add(res);
                    try { ScanFile(who, i, res, path, first, seen); }
                    catch (Exception e) { Write($"{who} collision #{i} {path}: error {e.GetType().Name}: {e.Message}"); }
                }
            }
            // forget entries that are no longer ours (file reloaded or freed); they need no write-back
            foreach (var g in _recs.Keys.ToList())
                if (!seen.Contains(g) && !StillOurs(g, _recs[g])) { Write($"    forgot {_recs[g].Where} (reloaded or gone)"); _recs.Remove(g); }
        }

        private void ScanFile(string who, int i, long res, string path, bool first, HashSet<long> seen)
        {
            string head = $"{who} collision #{i} {path} (0x{res:X})";
            var rtn = TypeName(res);
            if (!Is(rtn, "rObjCollision")) { if (first) Write($"{head}: type '{rtn}' is not rObjCollision, left as it is"); return; }

            // which nodes belong to a player attack (cached while the file's arrays stay the same)
            uint alen = 0; int icount = 0;
            long atk = 0, adata = 0, idxRes = 0, idata = 0;
            bool atkReadable = TryPtr(res + 0xB8, out atk) && TryRead(atk + 0xB8, out alen) && TryPtr(atk + 0xC8, out adata) && alen > 0 && alen <= 4096;
            bool idxReadable = TryPtr(res + 0xA8, out idxRes) && TryRead(idxRes + 0xB0, out icount) && TryPtr(idxRes + 0xA8, out idata) && icount > 0 && icount <= 4096;
            long sig = atk ^ (adata * 31) ^ ((long)alen << 48) ^ (idxRes * 17) ^ (idata * 7) ^ ((long)icount << 32);
            HashSet<int> attackNodes;
            int nAtkOk;
            if (_attackNodeCache.TryGetValue(res, out var c) && c.key == sig) { attackNodes = c.nodes; nAtkOk = c.atk; }
            else
            {
                var atkOk = new HashSet<int>();
                if (atkReadable)
                    for (int j = 0; j < alen; j++)
                        if (TryPtr(adata + j * 8L, out var ap) && Is(TypeName(ap), "cAttackParamPl")) atkOk.Add(j);
                attackNodes = new HashSet<int>();
                if (idxReadable && Is(TypeName(idxRes), "rCollIndex"))
                {
                    for (int k = 0; k < icount; k++)
                    {
                        long e = idata + k * 0x48L;
                        if (TryRead(e + 0x10, out int node) && TryRead(e + 0x20, out int ai) && atkOk.Contains(ai) && node >= 0) attackNodes.Add(node);
                    }
                }
                else if (first) Write($"{head}: index resource not readable or not rCollIndex");
                nAtkOk = atkOk.Count;
                _attackNodeCache[res] = (sig, attackNodes, alen, nAtkOk, icount);
            }

            if (!TryPtr(res + 0xB0, out var nodeRes) || !Is(TypeName(nodeRes), "rCollNode")
                || !TryRead(nodeRes + 0xB8, out uint ncount) || !TryPtr(nodeRes + 0xC8, out var ndata) || ncount == 0 || ncount > 4096)
            {
                if (first) Write($"{head}: node resource not readable or not rCollNode, left as it is");
                return;
            }
            if (first)
                Write($"{head}: {alen} attack params ({nAtkOk} cAttackParamPl), {icount} index entries, {ncount} nodes, " +
                      $"{attackNodes.Count} nodes used by attacks; scale {_scale:0.###}, radius scale {_rscale:0.###}");
            if (attackNodes.Count == 0) { if (first) Write($"{head}: no node is linked to a player attack, nothing changed"); return; }

            int changed = 0, again = 0, kept = 0, left = 0, odd = 0, rescaled = 0;
            for (int n = 0; n < ncount; n++)
            {
                if (!TryPtr(ndata + n * 8L, out var node)) continue;
                var ntn = TypeName(node);
                if (ntn == null || !ntn.StartsWith("cCollNode", StringComparison.Ordinal)) { if (first) Write($"    node {n}: type '{ntn}', skipped"); continue; }
                bool used = attackNodes.Contains(n);
                if (!TryPtr(node + 0x08, out var geomRes) || !Is(TypeName(geomRes), "rCollGeom") || !TryRead(geomRes, out long geomResVt))
                { if (first) Write($"    node {n}: no rCollGeom"); continue; }
                var gpath = ReadAscii(geomRes + 0x0C);
                if (gpath == null || (gpath.Length > 0 && !IsTarget(gpath))) { if (first) Write($"    node {n}: geometry file '{gpath}' is not a target, left as it is"); continue; }
                if (!TryRead(geomRes + 0xB0, out int gcount) || !TryPtr(geomRes + 0xC0, out var gdata) || gcount <= 0 || gcount > 1024) continue;
                for (int s = 0; s < gcount; s++)
                {
                    if (!TryPtr(gdata + s * 8L, out var g) || !Is(TypeName(g), "cCollGeom")) continue;
                    if (!TryRead(g, out long vt) || !TryRead(g + 0x08, out byte shape) || !TryRead(g + 0x10, out short j0) || !TryRead(g + 0x12, out short j1)) continue;
                    if (!ReadVals(g, out var cur)) { if (first) Write($"    node {n} geom {s}: values not readable or out of range, skipped"); continue; }
                    string key = $"{path}|{n}|{s}";
                    if (!used) { left++; if (first) Write($"    {key} {ShapeName(shape)} joints {j0}/{j1}: not an attack, left as it is: {Fmt(cur)}"); continue; }
                    if (shape > 2 || !seen.Add(g)) continue;

                    // the values as loaded: recorded the first time this hitbox is seen
                    bool firstSight = !_known.TryGetValue(key, out var orig);
                    if (firstSight) { orig = cur; _known[key] = cur; }
                    var done = Scaled(orig);
                    bool noChange = Same(orig, done); // scale 1 (or all values 0): the loaded values are the wanted ones
                    var rec = new Rec { Res = geomRes, ResVt = geomResVt, Slot = s, Vt = vt, Shape = shape, J0 = j0, J1 = j1, Orig = orig, Done = done, Where = key };

                    if (Same(cur, done)) // already scaled (or loaded values at scale 1): never scale again
                    {
                        if (!noChange) { _recs[g] = rec; kept++; }
                        continue;
                    }
                    // the only values ever scaled: the loaded ones, or exactly what this plugin wrote with an earlier scale
                    // of this session (then the new values are computed from the loaded ones, not from cur)
                    bool older = OlderScaling(orig, cur);
                    if (!Same(cur, orig) && !older)
                    {
                        _recs.Remove(g);
                        odd++;
                        if (_oddLogged.Add(key)) Write($"    {key}: values are neither the loaded nor the scaled ones, left as they are: {Fmt(cur)}");
                        continue;
                    }
                    if (WriteVals(g, done) && ReadVals(g, out var back) && Same(back, done))
                    {
                        if (noChange)
                        {
                            _recs.Remove(g);
                            _nRestored++;
                            rescaled++;
                            Write($"    {key}: an earlier scaling set back to the loaded values: {Fmt(cur)} -> {Fmt(done)}");
                            continue;
                        }
                        _recs[g] = rec;
                        NoteUsedScale();
                        if (older) { rescaled++; Write($"    {key}: an earlier scaling scaled again from the loaded values: {Fmt(cur)} -> {Fmt(done)}"); }
                        else if (firstSight) { changed++; Write($"    {key} {ShapeName(shape)} joints {j0}/{j1}: {Fmt(orig)} -> {Fmt(done)}"); }
                        else again++;
                        _nChanged++;
                    }
                    else
                    {
                        _recs.Remove(g);
                        WriteVals(g, cur); // put the found values back if a part of the write failed
                        Write($"    {key}: could not write, left as found");
                    }
                }
            }
            if (first || changed > 0 || again > 0 || rescaled > 0)
                Write($"{head}: scale {_scale:0.###}/{_rscale:0.###}: changed {changed}, changed again (file reloaded or scale changed) {again}, " +
                      $"earlier scaling redone {rescaled}, already changed {kept}, not attacks {left}, other values {odd}");
        }

        private readonly HashSet<string> _oddLogged = new();

        // The entry is still exactly what this plugin wrote, at the same place of the same rCollGeom. No game function
        // is called here (the rCollGeom's vtable is compared with the one seen when the value was written).
        private bool StillOurs(long g, Rec r)
        {
            if (!TryRead(g, out long vt) || vt != r.Vt || vt < _exeLo || vt >= _exeHi) return false;
            if (!TryRead(g + 0x08, out byte shape) || shape != r.Shape) return false;
            if (!TryRead(g + 0x10, out short j0) || j0 != r.J0 || !TryRead(g + 0x12, out short j1) || j1 != r.J1) return false;
            if (!ReadVals(g, out var cur) || !Same(cur, r.Done)) return false;
            if (!TryRead(r.Res, out long rvt) || rvt != r.ResVt || rvt < _exeLo || rvt >= _exeHi) return false;
            if (!TryRead(r.Res + 0xB0, out int gcount) || r.Slot >= gcount || !TryPtr(r.Res + 0xC0, out var gdata)) return false;
            return TryPtr(gdata + r.Slot * 8L, out var p) && p == g;
        }

        private void RestoreAll(string why)
        {
            int ok = 0, gone = 0;
            foreach (var g in _recs.Keys.ToList())
            {
                var r = _recs[g];
                try
                {
                    if (StillOurs(g, r) && WriteVals(g, r.Orig)) { ok++; _nRestored++; }
                    else gone++;
                }
                catch { gone++; }
                _recs.Remove(g);
            }
            if (ok + gone > 0) Write($"wrote back ({why}): {ok} hitbox shapes, {gone} not written back (file reloaded, gone or changed)");
        }

        // ---------- check in game: the world-space hitboxes the game builds (read only) ----------
        private readonly HashSet<long> _activeNodes = new();

        private void WatchActive(Player main)
        {
            var now = new HashSet<long>();
            foreach (var (who, comp) in Components(main))
            {
                if (!TryRead(comp + 0x158, out uint count) || !TryPtr(comp + 0x168, out var data) || count == 0 || count > 512) continue;
                for (int n = 0; n < count; n++)
                {
                    if (!TryPtr(data + n * 8L, out var node) || !TryRead(node + 0xB1, out byte act) || act == 0) continue;
                    now.Add(node);
                    if (_activeNodes.Contains(node)) continue;
                    TryRead(node + 0x70, out uint uid);
                    if (!TryRead(node + 0x58, out uint gc) || !TryPtr(node + 0x68, out var gd) || gc == 0 || gc > 32) continue;
                    var sb = new StringBuilder();
                    for (int k = 0; k < gc; k++)
                    {
                        if (!TryPtr(gd + k * 8L, out var go) || !TryPtr(go + 0x18, out var mg) || !TryRead(mg + 0x08, out int type)) continue;
                        // The world-space shape data starts at +0x20 in this build: sphere centre +0x20 and radius +0x2C,
                        // capsule ends +0x20 / +0x30 and radius +0x40, box (OBB) extent +0x60. The type name is checked too,
                        // so another object is never read as a shape.
                        string tn = TypeName(mg);
                        if (type == 5 && Is(tn, "MtGeomSphere") && TryRead(mg + 0x20, out V3 c) && TryRead(mg + 0x2C, out float r) && Sane(c) && Sane(r) && r >= 0)
                            sb.Append($" [sphere radius {r:0.##} at {c}]");
                        else if (type == 6 && Is(tn, "MtGeomCapsule") && TryRead(mg + 0x20, out V3 p1) && TryRead(mg + 0x30, out V3 p2) && TryRead(mg + 0x40, out float cr)
                                 && Sane(p1) && Sane(p2) && Sane(cr) && cr >= 0)
                        {
                            float dx = p2.X - p1.X, dy = p2.Y - p1.Y, dz = p2.Z - p1.Z;
                            sb.Append($" [capsule length {Math.Sqrt(dx * dx + dy * dy + dz * dz):0.##} radius {cr:0.##}]");
                        }
                        else if (type == 8 && Is(tn, "MtGeomOBB") && TryRead(mg + 0x60, out V3 ext) && Sane(ext)) sb.Append($" [obb extent {ext}]");
                        else sb.Append($" [type {type} {tn ?? "?"}, not read]");
                    }
                    Write($"active hitbox {who} uid 0x{uid:X} (scale {_scale:0.##}/{_rscale:0.##}{(_config.SoloOnly && !_solo.Solo ? ", not solo: loaded sizes" : "")}):{sb}");
                }
            }
            _activeNodes.Clear();
            _activeNodes.UnionWith(now);
        }

        private static bool Sane(float f) => !float.IsNaN(f) && !float.IsInfinity(f) && Math.Abs(f) < 1e6f;
        private static bool Sane(V3 v) => Sane(v.X) && Sane(v.Y) && Sane(v.Z);
    }
}
