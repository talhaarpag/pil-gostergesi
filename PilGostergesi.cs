// Pil Göstergesi - Aula SC900PRO mouse ve Compx 2.4G klavye için tepsi ikonu.
// Derleme: build.bat
//
// Protokol kaynakları (GitHub):
//  - Mouse 093A:522C (alıcı) / 622C (kablo), PixArt 8K: koleksiyon FF05:0001, mouse kendiliğinden
//    "09 <b> .." input raporu gönderir. b 1..100 = %b, b 129..228 = şarj oluyor, % = b-128.
//    (ferloom/Wireless-Device-Battery-Monitor src/drivers/incott.rs, OpenMouse, DillanCidral/Joule)
//  - Klavye 3554:FA09 Compx alıcı (AULA F87/F99 Pro vb.): koleksiyon FF02:0002, 20 baytlık rapor 0x13,
//    son bayt = ilk 19 baytın toplamı. Oturum 13 05 01, sorgu 13 4A 01 / 13 4A 00
//    -> 13 4A 01 00 02 <%> <durum>; itme 13 0A 01 00 04 05 <%> <durum>;
//    13 0A 01 00 04 02 00 = klavye kapalı/uykuda. Şarj: durum baytının üst yarısı dolu
//    (bu klavyede ölçüldü: pilde 01, kablo takılınca 11 sonra 10).
//    (battery-hub/battery-hub src/main/hid/drivers/compx.js)
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Text;
using System.IO;
using System.Runtime.InteropServices;
using System.Text.RegularExpressions;
using System.Threading;
using System.Windows.Forms;
using Microsoft.Win32;
using Microsoft.Win32.SafeHandles;

static class Hid
{
    [StructLayout(LayoutKind.Sequential)]
    struct SP_DEVICE_INTERFACE_DATA { public int cbSize; public Guid g; public int flags; public IntPtr r; }

    [DllImport("hid.dll")] static extern void HidD_GetHidGuid(out Guid g);
    [DllImport("hid.dll", SetLastError = true)] public static extern bool HidD_SetOutputReport(SafeFileHandle h, byte[] buf, int len);
    [DllImport("setupapi.dll", CharSet = CharSet.Unicode)] static extern IntPtr SetupDiGetClassDevs(ref Guid g, IntPtr e, IntPtr w, int f);
    [DllImport("setupapi.dll")] static extern bool SetupDiEnumDeviceInterfaces(IntPtr s, IntPtr d, ref Guid g, int i, ref SP_DEVICE_INTERFACE_DATA data);
    [DllImport("setupapi.dll", CharSet = CharSet.Unicode)] static extern bool SetupDiGetDeviceInterfaceDetail(IntPtr s, ref SP_DEVICE_INTERFACE_DATA d, IntPtr buf, int size, out int req, IntPtr dev);
    [DllImport("setupapi.dll")] static extern bool SetupDiDestroyDeviceInfoList(IntPtr s);
    [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
    static extern SafeFileHandle CreateFile(string p, uint access, uint share, IntPtr sa, uint disp, uint flags, IntPtr t);

    static List<string> Paths()
    {
        var list = new List<string>();
        Guid g; HidD_GetHidGuid(out g);
        IntPtr set = SetupDiGetClassDevs(ref g, IntPtr.Zero, IntPtr.Zero, 0x12); // PRESENT | DEVICEINTERFACE
        try
        {
            var d = new SP_DEVICE_INTERFACE_DATA(); d.cbSize = Marshal.SizeOf(d);
            for (int i = 0; SetupDiEnumDeviceInterfaces(set, IntPtr.Zero, ref g, i, ref d); i++)
            {
                int req; SetupDiGetDeviceInterfaceDetail(set, ref d, IntPtr.Zero, 0, out req, IntPtr.Zero);
                IntPtr buf = Marshal.AllocHGlobal(req);
                try
                {
                    Marshal.WriteInt32(buf, IntPtr.Size == 8 ? 8 : 6);
                    if (SetupDiGetDeviceInterfaceDetail(set, ref d, buf, req, out req, IntPtr.Zero))
                        list.Add(Marshal.PtrToStringUni(new IntPtr(buf.ToInt64() + 4)));
                }
                finally { Marshal.FreeHGlobal(buf); }
            }
        }
        finally { SetupDiDestroyDeviceInfoList(set); }
        return list;
    }

    // Yol, verilen parçalardan herhangi birini içeriyorsa döner (küçük harf karşılaştırma).
    public static string Find(params string[] anyOf)
    {
        foreach (var p in Paths())
        {
            string l = p.ToLowerInvariant();
            foreach (var s in anyOf) if (l.Contains(s)) return p;
        }
        return null;
    }

    public static SafeFileHandle Open(string path, bool write)
    {
        // Paylaşımlı açılır; Aula yazılımıyla çakışmaz.
        return CreateFile(path, write ? 0xC0000000 : 0x80000000, 3, IntPtr.Zero, 3, 0, IntPtr.Zero);
    }

    // ---------------- Tanınmayan cihaz taraması ----------------
    [StructLayout(LayoutKind.Sequential)]
    public struct SP_DEVINFO_DATA { public int cbSize; public Guid ClassGuid; public int DevInst; public IntPtr Reserved; }
    [StructLayout(LayoutKind.Sequential)]
    public struct DEVPROPKEY { public Guid fmtid; public uint pid; public DEVPROPKEY(string g, uint p) { fmtid = new Guid(g); pid = p; } }

    [DllImport("setupapi.dll", CharSet = CharSet.Unicode, EntryPoint = "SetupDiGetDeviceInterfaceDetailW")]
    static extern bool SetupDiGetDeviceInterfaceDetailDev(IntPtr s, ref SP_DEVICE_INTERFACE_DATA d, IntPtr buf, int size, out int req, ref SP_DEVINFO_DATA dev);
    [DllImport("setupapi.dll", CharSet = CharSet.Unicode, EntryPoint = "SetupDiGetDevicePropertyW")]
    public static extern bool SetupDiGetDeviceProperty(IntPtr s, ref SP_DEVINFO_DATA d, ref DEVPROPKEY key, out uint type, byte[] buf, int size, out int req, int flags);

    public static readonly DEVPROPKEY KapsayiciAnahtar = new DEVPROPKEY("8c7ed206-3f8a-4827-b3ab-ae9e1faefc6c", 2);

    public static Guid Kapsayici(IntPtr set, ref SP_DEVINFO_DATA d)
    {
        var buf = new byte[16]; uint type; int req; var k = KapsayiciAnahtar;
        return SetupDiGetDeviceProperty(set, ref d, ref k, out type, buf, buf.Length, out req, 0) && req == 16 ? new Guid(buf) : Guid.Empty;
    }

    // HID arayüz yolları ve her birinin kapsayıcı kimliği (ContainerId).
    static List<KeyValuePair<string, Guid>> PathsWithContainer()
    {
        var list = new List<KeyValuePair<string, Guid>>();
        Guid g; HidD_GetHidGuid(out g);
        IntPtr set = SetupDiGetClassDevs(ref g, IntPtr.Zero, IntPtr.Zero, 0x12);
        try
        {
            var d = new SP_DEVICE_INTERFACE_DATA(); d.cbSize = Marshal.SizeOf(d);
            for (int i = 0; SetupDiEnumDeviceInterfaces(set, IntPtr.Zero, ref g, i, ref d); i++)
            {
                var dev = new SP_DEVINFO_DATA(); dev.cbSize = Marshal.SizeOf(dev);
                int req; SetupDiGetDeviceInterfaceDetailDev(set, ref d, IntPtr.Zero, 0, out req, ref dev);
                IntPtr buf = Marshal.AllocHGlobal(req);
                try
                {
                    Marshal.WriteInt32(buf, IntPtr.Size == 8 ? 8 : 6);
                    if (SetupDiGetDeviceInterfaceDetailDev(set, ref d, buf, req, out req, ref dev))
                        list.Add(new KeyValuePair<string, Guid>(Marshal.PtrToStringUni(new IntPtr(buf.ToInt64() + 4)), Kapsayici(set, ref dev)));
                }
                finally { Marshal.FreeHGlobal(buf); }
            }
        }
        finally { SetupDiDestroyDeviceInfoList(set); }
        return list;
    }

    [DllImport("hid.dll")] static extern bool HidD_GetPreparsedData(SafeFileHandle h, out IntPtr pp);
    [DllImport("hid.dll")] static extern bool HidD_FreePreparsedData(IntPtr pp);
    [DllImport("hid.dll")] static extern int HidP_GetCaps(IntPtr pp, byte[] caps);
    [DllImport("hid.dll")] static extern int HidP_GetValueCaps(int type, byte[] caps, ref ushort len, IntPtr pp);
    [DllImport("hid.dll")] static extern int HidP_GetButtonCaps(int type, byte[] caps, ref ushort len, IntPtr pp);
    [DllImport("hid.dll")] static extern bool HidD_GetProductString(SafeFileHandle h, byte[] buf, int len);
    [DllImport("hid.dll")] static extern bool HidD_GetManufacturerString(SafeFileHandle h, byte[] buf, int len);
    [DllImport("hid.dll", SetLastError = true)] static extern bool HidD_GetFeature(SafeFileHandle h, byte[] buf, int len);
    [DllImport("kernel32.dll")] static extern bool CancelIoEx(SafeFileHandle h, IntPtr ov);
    [DllImport("setupapi.dll")] static extern bool SetupDiEnumDeviceInfo(IntPtr s, int i, ref SP_DEVINFO_DATA d);
    [DllImport("setupapi.dll", CharSet = CharSet.Unicode)]
    static extern bool SetupDiGetDeviceRegistryProperty(IntPtr s, ref SP_DEVINFO_DATA d, int prop, out int type, byte[] buf, int size, out int req);

    const int HIDP_STATUS_SUCCESS = 0x00110000;
    static readonly string[] RaporTipi = { "giriş", "çıkış", "feature" };

    static SafeFileHandle OpenQuery(string path) { return CreateFile(path, 0, 3, IntPtr.Zero, 3, 0, IntPtr.Zero); }

    static string HidString(SafeFileHandle h, bool urun)
    {
        var buf = new byte[512];
        bool ok = urun ? HidD_GetProductString(h, buf, buf.Length) : HidD_GetManufacturerString(h, buf, buf.Length);
        if (!ok) return "";
        string s = System.Text.Encoding.Unicode.GetString(buf);
        int z = s.IndexOf('\0');
        return (z >= 0 ? s.Substring(0, z) : s).Trim();
    }

    // HIDP_CAPS ve HIDP_VALUE/BUTTON_CAPS bayt düzeninden okunur (64 / 72 bayt).
    public static bool Feature(SafeFileHandle h, byte id, int uzunluk)
    {
        var buf = new byte[uzunluk]; buf[0] = id;
        return HidD_GetFeature(h, buf, buf.Length);
    }

    public static HidArayuz ArayuzOku(string path, SafeFileHandle h)
    {
        IntPtr pp;
        if (!HidD_GetPreparsedData(h, out pp)) return null;
        try
        {
            var caps = new byte[64];
            if (HidP_GetCaps(pp, caps) != HIDP_STATUS_SUCCESS) return null;
            var a = new HidArayuz
            {
                Yol = path,
                Ust = new Usage(BitConverter.ToUInt16(caps, 2), BitConverter.ToUInt16(caps, 0)),
                GirisUz = BitConverter.ToUInt16(caps, 4),
                CikisUz = BitConverter.ToUInt16(caps, 6),
                FeatureUz = BitConverter.ToUInt16(caps, 8),
            };
            int[] dugme = { BitConverter.ToUInt16(caps, 46), BitConverter.ToUInt16(caps, 52), BitConverter.ToUInt16(caps, 58) };
            int[] deger = { BitConverter.ToUInt16(caps, 48), BitConverter.ToUInt16(caps, 54), BitConverter.ToUInt16(caps, 60) };
            for (int t = 0; t < 3; t++)
            {
                if (deger[t] > 0)
                {
                    ushort n = (ushort)deger[t]; var b = new byte[72 * n];
                    if (HidP_GetValueCaps(t, b, ref n, pp) == HIDP_STATUS_SUCCESS)
                        for (int i = 0; i < n; i++) a.Caps.Add(CapSatiri(RaporTipi[t], b, i * 72, true));
                }
                if (dugme[t] > 0)
                {
                    ushort n = (ushort)dugme[t]; var b = new byte[72 * n];
                    if (HidP_GetButtonCaps(t, b, ref n, pp) == HIDP_STATUS_SUCCESS)
                        for (int i = 0; i < n; i++) a.Caps.Add(CapSatiri(RaporTipi[t] + " düğme", b, i * 72, false));
                }
            }
            return a;
        }
        finally { HidD_FreePreparsedData(pp); }
    }

    static string CapSatiri(string tip, byte[] b, int o, bool deger)
    {
        bool aralik = b[o + 12] != 0;
        ushort umin = BitConverter.ToUInt16(b, o + 56), umax = BitConverter.ToUInt16(b, o + 58);
        string s = tip + " id=0x" + b[o + 2].ToString("X2") + " sayfa=" + BitConverter.ToUInt16(b, o).ToString("X4")
            + " kullanım=" + umin.ToString("X4") + (aralik ? "-" + umax.ToString("X4") : "");
        if (deger)
            s += " bit=" + BitConverter.ToUInt16(b, o + 18) + " adet=" + BitConverter.ToUInt16(b, o + 20)
               + " min=" + BitConverter.ToInt32(b, o + 40) + " max=" + BitConverter.ToInt32(b, o + 44);
        return s;
    }

    // USB ses (Media sınıfı) cihazlarının VID/PID kimlikleri: "VVVV-PPPP".
    static HashSet<string> SesCihazlari()
    {
        var set = new HashSet<string>();
        Guid media = new Guid("4d36e96c-e325-11ce-bfc1-08002be10318");
        IntPtr s = SetupDiGetClassDevs(ref media, IntPtr.Zero, IntPtr.Zero, 0x2); // PRESENT
        try
        {
            var d = new SP_DEVINFO_DATA(); d.cbSize = Marshal.SizeOf(d);
            for (int i = 0; SetupDiEnumDeviceInfo(s, i, ref d); i++)
            {
                var buf = new byte[2048]; int type, req;
                if (!SetupDiGetDeviceRegistryProperty(s, ref d, 1 /* SPDRP_HARDWAREID */, out type, buf, buf.Length, out req)) continue;
                string hw = System.Text.Encoding.Unicode.GetString(buf, 0, Math.Max(0, Math.Min(req, buf.Length)));
                if (!hw.StartsWith("USB\\", StringComparison.OrdinalIgnoreCase)) continue;
                ushort v, p;
                if (Cihaz.VidPid(hw, out v, out p)) set.Add(v.ToString("X4") + "-" + p.ToString("X4"));
            }
        }
        finally { SetupDiDestroyDeviceInfoList(s); }
        return set;
    }

    static readonly Regex YolMac = new Regex(@"_([0-9a-f]{12})(?:&|#|$)", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);

    // USB ve Bluetooth HID cihazları, VID/PID'ye göre gruplanmış. Dahili (I2C/ACPI/PS2) cihazlar dahil değil.
    public static List<CihazKaydi> Tara()
    {
        var cihazlar = new Dictionary<string, CihazKaydi>();
        var usages = new Dictionary<string, List<Usage>>();
        HashSet<string> ses = null;
        foreach (var pk in PathsWithContainer())
        {
            string path = pk.Key;
            try
            {
                var bag = Cihaz.BaglantiTuru(path);
                ushort vid, pid;
                if (bag == Baglanti.Dahili || Cihaz.BilgisayarinParcasi(pk.Value) || !Cihaz.VidPid(path, out vid, out pid)) continue;
                var c = new CihazKaydi { Vid = vid, Pid = pid, VidVar = true, Bag = bag };
                c.Kimlik = Cihaz.Kimlik(c);
                CihazKaydi mevcut;
                if (!cihazlar.TryGetValue(c.Kimlik, out mevcut))
                {
                    var mm = YolMac.Match(path);
                    if (mm.Success) c.MacSon2 = mm.Groups[1].Value.Substring(8).ToUpperInvariant();
                    cihazlar[c.Kimlik] = mevcut = c;
                    usages[c.Kimlik] = new List<Usage>();
                }
                using (var h = OpenQuery(path))
                {
                    if (h.IsInvalid) continue;
                    if (mevcut.Urun.Length == 0) mevcut.Urun = HidString(h, true);
                    if (mevcut.Uretici.Length == 0) mevcut.Uretici = HidString(h, false);
                    var a = ArayuzOku(path, h);
                    if (a == null) continue;
                    mevcut.Arayuzler.Add(a);
                    usages[mevcut.Kimlik].Add(a.Ust);
                }
            }
            catch (Exception) { }
        }
        foreach (var c in cihazlar.Values)
        {
            bool sesVar = false;
            if (c.Bag == Baglanti.Usb)
            {
                if (ses == null) { try { ses = SesCihazlari(); } catch (Exception) { ses = new HashSet<string>(); } }
                sesVar = ses.Contains(c.Kimlik);
            }
            c.Tur = Cihaz.HidTuru(usages[c.Kimlik], sesVar);
        }
        return new List<CihazKaydi>(cihazlar.Values);
    }

    // Üreticiye özel (FFxx) arayüzlerden "milisaniye" boyunca ham giriş raporu toplar, feature raporlarını dener.
    // Cihaza hiçbir komut göndermez. Hata fırlatmaz.
    public static string OrnekAl(CihazKaydi c, int milisaniye)
    {
        var sonuc = new System.Text.StringBuilder();
        var isler = new List<Thread>();
        var metinler = new List<System.Text.StringBuilder>();
        foreach (var a in c.Arayuzler)
        {
            if (!Cihaz.OrnekAlinabilir(a.Ust.Page)) continue;
            var sb = new System.Text.StringBuilder();
            metinler.Add(sb);
            var arayuz = a;
            var t = new Thread(delegate () { ArayuzOrnegi(arayuz, milisaniye, sb); });
            t.IsBackground = true; t.Start(); isler.Add(t);
        }
        foreach (var t in isler) t.Join(milisaniye + 3000);
        foreach (var sb in metinler) lock (sb) sonuc.Append(sb.ToString());
        if (metinler.Count == 0) sonuc.AppendLine("üreticiye özel kanal yok, örnek alınmadı");
        return sonuc.ToString().TrimEnd();
    }

    static void ArayuzOrnegi(HidArayuz a, int milisaniye, System.Text.StringBuilder sb)
    {
        string bas = "[" + a.Ust.Page.ToString("X4") + ":" + a.Ust.Id.ToString("X4") + "] ";
        try
        {
            using (var h = CreateFile(a.Yol, 0x80000000, 3, IntPtr.Zero, 3, 0x40000000 /* OVERLAPPED */, IntPtr.Zero))
            {
                if (h.IsInvalid) { lock (sb) sb.AppendLine(bas + "örnek alınamadı: kanal açılamadı (hata " + Marshal.GetLastWin32Error() + ")"); return; }
                if (a.FeatureUz > 0) using (var fh = Open(a.Yol, false)) if (!fh.IsInvalid) FeatureDene(a, fh, bas, sb);
                if (a.GirisUz == 0) { lock (sb) sb.AppendLine(bas + "giriş raporu yok"); return; }
                int satir = 0;
                using (var fs = new FileStream(h, FileAccess.Read, 1, true))
                {
                    var buf = new byte[a.GirisUz];
                    DateTime son = DateTime.Now.AddMilliseconds(milisaniye);
                    while (true)
                    {
                        int kalan = (int)(son - DateTime.Now).TotalMilliseconds;
                        if (kalan <= 0) break;
                        var ar = fs.BeginRead(buf, 0, buf.Length, null, null);
                        if (!ar.AsyncWaitHandle.WaitOne(kalan))
                        {
                            CancelIoEx(h, IntPtr.Zero);
                            try { fs.EndRead(ar); } catch (Exception) { }
                            break;
                        }
                        int n = fs.EndRead(ar);
                        if (n <= 0) break;
                        if (satir++ < 200) lock (sb) sb.AppendLine(bas + DateTime.Now.ToString("HH:mm:ss.fff") + "  " + Hex(buf, n));
                    }
                }
                if (satir == 0) lock (sb) sb.AppendLine(bas + "veri gelmedi (cihazı oynat ya da bir tuşa bas)");
            }
        }
        catch (Exception e) { lock (sb) sb.AppendLine(bas + "örnek alınamadı: " + e.Message); }
    }

    static void FeatureDene(HidArayuz a, SafeFileHandle h, string bas, System.Text.StringBuilder sb)
    {
        var idler = new SortedSet<byte>();
        var rx = new Regex(@"^feature.* id=0x([0-9A-F]{2})");
        foreach (var cap in a.Caps) { var m = rx.Match(cap); if (m.Success) idler.Add(Convert.ToByte(m.Groups[1].Value, 16)); }
        if (idler.Count == 0) idler.Add(0);
        foreach (byte id in idler)
        {
            var buf = new byte[a.FeatureUz]; buf[0] = id;
            bool ok = HidD_GetFeature(h, buf, buf.Length);
            lock (sb) sb.AppendLine(bas + "feature id=0x" + id.ToString("X2") + ": "
                + (ok ? Hex(buf, buf.Length) : "okunamadı (hata " + Marshal.GetLastWin32Error() + ")"));
        }
    }

    static string Hex(byte[] b, int n)
    {
        var s = new System.Text.StringBuilder();
        for (int i = 0; i < n; i++) { if (i > 0) s.Append(' '); s.Append(b[i].ToString("X2")); }
        return s.ToString();
    }
}

enum Baglanti { Dahili, Usb, BtClassic, BtLe }
[Flags] enum CihazTuru { Yok = 0, Mouse = 1, Klavye = 2, Kulaklik = 4, Kumanda = 8 }
struct Usage { public ushort Page, Id; public Usage(ushort p, ushort i) { Page = p; Id = i; } }

// Cihaz yolu çözümleme ve sınıflandırma (saf mantık, Testler.cs ile test edilir).
static class Cihaz
{
    static readonly Regex UsbVidPid = new Regex(@"vid_([0-9a-f]{4})&pid_([0-9a-f]{4})", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);
    static readonly Regex BtVidPid = new Regex(@"vid&([0-9a-f]{4,8})_pid&([0-9a-f]{4})", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);

    public static Baglanti BaglantiTuru(string yol)
    {
        string l = yol.ToLowerInvariant();
        if (l.Contains("{00001124-")) return Baglanti.BtClassic;
        if (l.Contains("{00001812-")) return Baglanti.BtLe;
        if (l.Contains("vid_")) return Baglanti.Usb;
        return Baglanti.Dahili;
    }

    public static bool VidPid(string yol, out ushort vid, out ushort pid)
    {
        vid = 0; pid = 0;
        var m = UsbVidPid.Match(yol);
        if (!m.Success) m = BtVidPid.Match(yol);
        if (!m.Success) return false;
        string v = m.Groups[1].Value;
        vid = Convert.ToUInt16(v.Substring(v.Length - 4), 16);
        pid = Convert.ToUInt16(m.Groups[2].Value, 16);
        return true;
    }

    static readonly Guid BilgisayarKapsayicisi = new Guid("00000000-0000-0000-ffff-ffffffffffff");

    // Windows, bilgisayara gömülü cihazları (USB'ye bağlı dahili klavye dahil) bu kapsayıcıya koyar.
    public static bool BilgisayarinParcasi(Guid kapsayici) { return kapsayici == BilgisayarKapsayicisi; }

    public static bool Tanidik(ushort vid, ushort pid)
    {
        return (vid == 0x093A && (pid == 0x522C || pid == 0x622C)) || (vid == 0x3554 && pid == 0xFA09)
            || (vid == 0x054C && (pid == 0x0CE6 || pid == 0x0DF2));   // DualSense / DualSense Edge
    }

    public static CihazTuru HidTuru(IEnumerable<Usage> ustKullanimlar, bool sesArayuzu)
    {
        var t = sesArayuzu ? CihazTuru.Kulaklik : CihazTuru.Yok;
        foreach (var u in ustKullanimlar)
        {
            if (u.Page == 0x01 && u.Id == 0x02) t |= CihazTuru.Mouse;
            else if (u.Page == 0x01 && u.Id == 0x06) t |= CihazTuru.Klavye;
            else if (u.Page == 0x0B) t |= CihazTuru.Kulaklik;
        }
        return t;
    }

    // Bluetooth Class of Device: ana sınıf 0x04 ses/görüntü, 0x05 çevre birimi (alt bitler 6-7: 1 klavye, 2 mouse, 3 ikisi).
    public static CihazTuru CodTuru(uint cod)
    {
        uint ana = (cod >> 8) & 0x1F;
        if (ana == 0x04) return CihazTuru.Kulaklik;
        if (ana == 0x05)
        {
            uint alt = (cod >> 6) & 0x3;
            var t = CihazTuru.Yok;
            if ((alt & 1) != 0) t |= CihazTuru.Klavye;
            if ((alt & 2) != 0) t |= CihazTuru.Mouse;
            return t;
        }
        return CihazTuru.Yok;
    }

    // Ses servisleri: A2DP sink 110B, HFP 111E, HSP 1108.
    public static CihazTuru ServisTuru(IEnumerable<Guid> servisler)
    {
        foreach (var g in servisler)
        {
            uint kisa = BitConverter.ToUInt32(g.ToByteArray(), 0);
            if (kisa == 0x110B || kisa == 0x111E || kisa == 0x1108) return CihazTuru.Kulaklik;
        }
        return CihazTuru.Yok;
    }

    // Ham örnek yalnızca üreticiye özel kanallardan alınır; standart klavye/mouse kanalları asla okunmaz.
    public static bool OrnekAlinabilir(ushort usagePage) { return usagePage >= 0xFF00; }

    public static bool Tanimsiz(CihazKaydi c)
    {
        return c.Tur != CihazTuru.Yok && c.Bag != Baglanti.Dahili && c.Pil < 0 && !(c.VidVar && Tanidik(c.Vid, c.Pid));
    }

    public static string Kimlik(CihazKaydi c)
    {
        return c.VidVar ? c.Vid.ToString("X4") + "-" + c.Pid.ToString("X4") : "BT-" + c.MacSon2;
    }

    // Verilen türdeki (kombo cihazlar dahil) en düşük pilli cihaz; yoksa null.
    public static CihazKaydi Sec(IEnumerable<CihazKaydi> pilliler, CihazTuru tur)
    {
        CihazKaydi en = null;
        foreach (var c in pilliler)
            if ((c.Tur & tur) != 0 && c.Pil >= 0 && (en == null || c.Pil < en.Pil)) en = c;
        return en;
    }

    // Bu taramada olup önceki taramada olmayan kimlikler (açılış ya da yeniden bağlanma).
    public static List<string> YeniGelenler(ICollection<string> oncekiTarama, ICollection<string> buTarama)
    {
        var r = new List<string>();
        foreach (var k in buTarama) if (!oncekiTarama.Contains(k)) r.Add(k);
        return r;
    }

    // HID ve Bluetooth taramalarını aynı Kimlik üzerinden tek kayıtta birleştirir.
    public static List<CihazKaydi> Esle(List<CihazKaydi> hid, List<CihazKaydi> bt)
    {
        var sonuc = new List<CihazKaydi>(hid);
        foreach (var b in bt)
        {
            var h = sonuc.Find(delegate (CihazKaydi x) { return x.Kimlik == b.Kimlik; });
            if (h == null) { sonuc.Add(b); continue; }
            h.Tur |= b.Tur;
            if (b.Pil >= 0) h.Pil = b.Pil;
            if (b.VerilenAd.Length > 0) h.VerilenAd = b.VerilenAd;
            if (b.MacSon2.Length > 0) h.MacSon2 = b.MacSon2;
            foreach (var g in b.Servisler) if (!h.Servisler.Contains(g)) h.Servisler.Add(g);
        }
        return sonuc;
    }
}

// Bluetooth cihaz düğümleri (BTHENUM / BTHLE / BTHLEDEVICE): Windows'un bildiği pil, tür ve servisler.
static class Bt
{
    [DllImport("setupapi.dll", CharSet = CharSet.Unicode, EntryPoint = "SetupDiGetClassDevsW")]
    static extern IntPtr SetupDiGetClassDevs(IntPtr g, string enumerator, IntPtr w, int f);
    [DllImport("setupapi.dll")] static extern bool SetupDiEnumDeviceInfo(IntPtr s, int i, ref Hid.SP_DEVINFO_DATA d);
    [DllImport("setupapi.dll")] static extern bool SetupDiDestroyDeviceInfoList(IntPtr s);
    [DllImport("setupapi.dll", CharSet = CharSet.Unicode, EntryPoint = "SetupDiGetDeviceInstanceIdW")]
    static extern bool SetupDiGetDeviceInstanceId(IntPtr s, ref Hid.SP_DEVINFO_DATA d, System.Text.StringBuilder id, int size, out int req);

    static readonly Hid.DEVPROPKEY PilAnahtar = new Hid.DEVPROPKEY("104EA319-6EE2-4701-BD47-8DDBF425BBE5", 2);
    static readonly Hid.DEVPROPKEY BagliAnahtar = new Hid.DEVPROPKEY("83DA6326-97A6-4088-9453-A1923F573B29", 15);
    static readonly Hid.DEVPROPKEY CodAnahtar = new Hid.DEVPROPKEY("2BD67D8B-8BEB-48D5-87E0-6CDA3428040A", 10);
    static readonly Hid.DEVPROPKEY AdresAnahtar = new Hid.DEVPROPKEY("2BD67D8B-8BEB-48D5-87E0-6CDA3428040A", 1);
    static readonly Hid.DEVPROPKEY AdAnahtar = new Hid.DEVPROPKEY("a45c254e-df1c-4efd-8020-67d146a850e0", 14);
    static readonly Hid.DEVPROPKEY DonanimAnahtar = new Hid.DEVPROPKEY("a45c254e-df1c-4efd-8020-67d146a850e0", 3);
    static readonly Regex ServisUuid = new Regex(@"^bth(?:enum|ledevice)\\\{([0-9a-f-]{36})\}", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);

    static byte[] Ozellik(IntPtr set, ref Hid.SP_DEVINFO_DATA d, Hid.DEVPROPKEY k)
    {
        var buf = new byte[1024]; uint type; int req;
        if (!Hid.SetupDiGetDeviceProperty(set, ref d, ref k, out type, buf, buf.Length, out req, 0) || req <= 0) return null;
        var r = new byte[Math.Min(req, buf.Length)]; Array.Copy(buf, r, r.Length); return r;
    }

    static string Metin(byte[] b) { return b == null ? "" : System.Text.Encoding.Unicode.GetString(b).TrimEnd('\0'); }

    class Grup { public CihazKaydi K = new CihazKaydi(); public bool Bagli; public uint Cod; public bool Le; }

    // Yalnızca şu an bağlı cihazlar. Pil Windows'tan, yoksa -1.
    public static List<CihazKaydi> Tara()
    {
        var gruplar = new Dictionary<Guid, Grup>();
        foreach (var en in new[] { "BTHENUM", "BTHLE", "BTHLEDEVICE" })
        {
            IntPtr set = SetupDiGetClassDevs(IntPtr.Zero, en, IntPtr.Zero, 0x2 | 0x4); // PRESENT | ALLCLASSES
            if (set == IntPtr.Zero || set == new IntPtr(-1)) continue;
            try
            {
                var d = new Hid.SP_DEVINFO_DATA(); d.cbSize = Marshal.SizeOf(d);
                for (int i = 0; SetupDiEnumDeviceInfo(set, i, ref d); i++)
                {
                    try { DugumOku(set, ref d, en, gruplar); } catch (Exception) { }
                }
            }
            finally { SetupDiDestroyDeviceInfoList(set); }
        }
        var sonuc = new List<CihazKaydi>();
        foreach (var g in gruplar.Values)
        {
            if (!g.Bagli) continue;
            var c = g.K;
            c.Bag = g.Le ? Baglanti.BtLe : Baglanti.BtClassic;
            c.Tur = Cihaz.CodTuru(g.Cod) | Cihaz.ServisTuru(c.Servisler);
            c.Kimlik = Cihaz.Kimlik(c);
            if (c.Kimlik == "BT-") continue;   // ne VID/PID ne adres var
            sonuc.Add(c);
        }
        return sonuc;
    }

    static void DugumOku(IntPtr set, ref Hid.SP_DEVINFO_DATA d, string en, Dictionary<Guid, Grup> gruplar)
    {
        Guid kap = Hid.Kapsayici(set, ref d);
        if (kap == Guid.Empty || Cihaz.BilgisayarinParcasi(kap)) return;
        Grup g;
        if (!gruplar.TryGetValue(kap, out g)) gruplar[kap] = g = new Grup();
        var c = g.K;
        if (en != "BTHENUM") g.Le = true;

        var sb = new System.Text.StringBuilder(512); int req;
        string id = SetupDiGetDeviceInstanceId(set, ref d, sb, sb.Capacity, out req) ? sb.ToString() : "";
        var m = ServisUuid.Match(id);
        if (m.Success) { var u = new Guid(m.Groups[1].Value); if (!c.Servisler.Contains(u)) c.Servisler.Add(u); }

        var b = Ozellik(set, ref d, BagliAnahtar);
        if (b != null && b.Length >= 1 && b[0] != 0) g.Bagli = true;
        b = Ozellik(set, ref d, PilAnahtar);
        if (b != null && b.Length >= 1 && b[0] <= 100) c.Pil = b[0];
        b = Ozellik(set, ref d, CodAnahtar);
        if (b != null && b.Length >= 4 && g.Cod == 0) g.Cod = BitConverter.ToUInt32(b, 0);
        string adres = Metin(Ozellik(set, ref d, AdresAnahtar));
        if (adres.Length >= 4 && c.MacSon2.Length == 0) c.MacSon2 = adres.Substring(adres.Length - 4).ToUpperInvariant();
        foreach (var hw in Metin(Ozellik(set, ref d, DonanimAnahtar)).Split('\0'))
        {
            ushort v, p;
            if (!c.VidVar && Cihaz.VidPid(hw, out v, out p)) { c.Vid = v; c.Pid = p; c.VidVar = true; }
        }
        // Kullanıcının verdiği ad ana düğümde (BTHENUM\DEV_xxx / BTHLE\DEV_xxx) durur.
        if (id.IndexOf("\\DEV_", StringComparison.OrdinalIgnoreCase) > 0 && c.VerilenAd.Length == 0)
            c.VerilenAd = Metin(Ozellik(set, ref d, AdAnahtar));
    }
}

// Tanınmayan cihaz raporu: dosya adı, gizleme, metin birleştirme (saf mantık).
static class Rapor
{
    const string OrnekAyrac = "=== Örnek ";
    const string Zaman = "yyyy-MM-dd HH:mm:ss";
    const int EnFazlaOrnek = 5;
    static readonly Regex Mac = new Regex(@"(?<![0-9a-f-])[0-9a-f]{12}(?![0-9a-f])", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);

    public static string DosyaAdi(CihazKaydi c)
    {
        string ad = (c.Uretici + " " + c.Urun).Trim();
        foreach (char ch in Path.GetInvalidFileNameChars()) ad = ad.Replace(ch.ToString(), "");
        ad = ad.Trim();
        if (ad.Length > 60) ad = ad.Substring(0, 60).Trim();
        return ad.Length == 0 ? c.Kimlik + ".txt" : ad + "_" + c.Kimlik + ".txt";
    }

    public static string MacSon2(ulong adres) { return (adres & 0xFFFF).ToString("X4"); }

    // Kullanıcı klasörünü, kullanıcı adını ve tam MAC adreslerini (son 4 hex hariç) metinden çıkarır.
    public static string Gizle(string metin, string kullaniciAdi, string profilYolu)
    {
        if (!string.IsNullOrEmpty(profilYolu))
            metin = Regex.Replace(metin, Regex.Escape(profilYolu), "%USERPROFILE%", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);
        if (!string.IsNullOrEmpty(kullaniciAdi))
            metin = Regex.Replace(metin, Regex.Escape(kullaniciAdi), "<kullanıcı>", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);
        return Mac.Replace(metin, delegate (Match m) { return "xxxxxxxx" + m.Value.Substring(8); });
    }

    static string TurAdi(CihazTuru t)
    {
        var p = new List<string>();
        if ((t & CihazTuru.Mouse) != 0) p.Add("mouse");
        if ((t & CihazTuru.Klavye) != 0) p.Add("klavye");
        if ((t & CihazTuru.Kulaklik) != 0) p.Add("kulaklık");
        return p.Count == 0 ? "bilinmiyor" : string.Join("+", p.ToArray());
    }

    static string BagAdi(Baglanti b)
    {
        return b == Baglanti.Usb ? "USB" : b == Baglanti.BtClassic ? "Bluetooth Classic" : b == Baglanti.BtLe ? "Bluetooth LE" : "dahili";
    }

    public static string Govde(CihazKaydi c)
    {
        var s = new System.Text.StringBuilder();
        string ad = (c.Uretici + " " + c.Urun).Trim();
        s.AppendLine("Cihaz: " + (ad.Length == 0 ? "(adsız)" : ad));
        s.AppendLine("Kimlik: " + c.Kimlik);
        if (c.VidVar) s.AppendLine("VID/PID: " + c.Vid.ToString("X4") + ":" + c.Pid.ToString("X4"));
        s.AppendLine("Bağlantı: " + BagAdi(c.Bag));
        s.AppendLine("Tür: " + TurAdi(c.Tur));
        if (c.VerilenAd.Length > 0) s.AppendLine("Windows'taki adı: " + c.VerilenAd);
        if (c.Pil >= 0) s.AppendLine("Windows pili: %" + c.Pil);
        if (c.Bag == Baglanti.BtClassic || c.Bag == Baglanti.BtLe)
        {
            var sv = new List<string>();
            foreach (var g in c.Servisler) sv.Add(g.ToString());
            s.AppendLine("Servisler: " + (sv.Count == 0 ? "-" : string.Join(", ", sv.ToArray())));
        }
        string exe = Application.ExecutablePath;
        s.AppendLine("Uygulama: Pil Göstergesi " + (File.Exists(exe) ? File.GetLastWriteTime(exe).ToString("yyyy-MM-dd") : "?"));
        s.AppendLine("Windows: " + WindowsSurumu());
        foreach (var a in c.Arayuzler)
        {
            s.AppendLine();
            s.AppendLine("--- Arayüz " + a.Ust.Page.ToString("X4") + ":" + a.Ust.Id.ToString("X4"));
            s.AppendLine("Yol: " + a.Yol);
            s.AppendLine("Rapor uzunlukları: giriş=" + a.GirisUz + " çıkış=" + a.CikisUz + " feature=" + a.FeatureUz);
            foreach (var cap in a.Caps) s.AppendLine(cap);
        }
        return Gizle(s.ToString().TrimEnd(),
            Environment.UserName, Environment.GetFolderPath(Environment.SpecialFolder.UserProfile));
    }

    static string WindowsSurumu()
    {
        try
        {
            using (var k = Registry.LocalMachine.OpenSubKey(@"SOFTWARE\Microsoft\Windows NT\CurrentVersion"))
                return k.GetValue("ProductName") + " " + k.GetValue("DisplayVersion") + " (derleme " + k.GetValue("CurrentBuild") + ")";
        }
        catch (Exception) { return Environment.OSVersion.Version.ToString(); }
    }

    // mevcut: dosyanın şu anki içeriği (yoksa null). ornek: yeni örnek bloğu (yoksa null, blok eklenmez).
    public static string Birlestir(string mevcut, string govde, string ornek, DateTime simdi)
    {
        string ilk = simdi.ToString(Zaman);
        var bloklar = new List<string>();
        if (mevcut != null)
        {
            var m = Regex.Match(mevcut, @"(?m)^İlk görülme: ([^\r\n]+)");
            if (m.Success) ilk = m.Groups[1].Value.Trim();
            var parcalar = Regex.Split(mevcut, "(?m)^(?=" + OrnekAyrac + ")");
            for (int i = 1; i < parcalar.Length; i++) bloklar.Add(parcalar[i].TrimEnd());
        }
        if (ornek != null) bloklar.Add(OrnekAyrac + simdi.ToString(Zaman) + " ===\r\n" + ornek.TrimEnd());
        if (bloklar.Count > EnFazlaOrnek) bloklar.RemoveRange(0, bloklar.Count - EnFazlaOrnek);

        var s = new System.Text.StringBuilder();
        s.Append("Pil Göstergesi - tanınmayan cihaz raporu\r\n");
        s.Append("İlk görülme: " + ilk + "\r\n");
        s.Append("Son görülme: " + simdi.ToString(Zaman) + "\r\n\r\n");
        s.Append(govde.TrimEnd() + "\r\n");
        foreach (var b in bloklar) s.Append("\r\n" + b + "\r\n");
        return s.ToString();
    }

    public static string BildirimMetni(IList<string> adlar)
    {
        return adlar.Count == 1
            ? "Tanınmayan cihaz: " + adlar[0] + ". Bilgileri rapora kaydedildi."
            : adlar.Count + " tanınmayan cihaz bulundu. Bilgileri rapora kaydedildi.";
    }

    public static string AcilacakYol(string klasor)
    {
        if (!Directory.Exists(klasor)) return null;
        var f = Directory.GetFiles(klasor, "*.txt");
        return f.Length == 0 ? null : f.Length == 1 ? f[0] : klasor;
    }

    public static string Klasor(string exeKlasoru, Func<string, bool> yazilabilir)
    {
        if (yazilabilir(exeKlasoru)) return Path.Combine(exeKlasoru, "rapor");
        return Path.Combine(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "PilGostergesi"), "rapor");
    }

    public static bool Yazilabilir(string klasor)
    {
        try
        {
            string p = Path.Combine(klasor, ".yazma-testi-" + Guid.NewGuid().ToString("N"));
            File.WriteAllText(p, ""); File.Delete(p);
            return true;
        }
        catch (Exception) { return false; }
    }
}

class HidArayuz
{
    public string Yol; public Usage Ust; public int GirisUz, CikisUz, FeatureUz;
    public List<string> Caps = new List<string>();
}

class CihazKaydi
{
    public string Kimlik; public ushort Vid, Pid; public bool VidVar; public Baglanti Bag;
    public CihazTuru Tur; public string Uretici = "", Urun = "", VerilenAd = "", MacSon2 = "";
    public List<HidArayuz> Arayuzler = new List<HidArayuz>();
    public List<Guid> Servisler = new List<Guid>();
    public int Pil = -1;   // Windows'un bildirdiği Bluetooth pili, yoksa -1
}

static class Cizim
{
    // Şarj çubuğunun dolu kısmının genişliği: toplam genişliğin pct kadarı, piksel birimine (u) yuvarlanır.
    // Şarj 0'dan büyükse en az bir birim görünür.
    public static int Doluluk(int pct, int toplam, int u)
    {
        if (pct <= 0) return 0;
        int birim = toplam / u;
        int d = (int)Math.Round(Math.Min(pct, 100) * birim / 100.0);
        if (d < 1) d = 1;
        return d * u;
    }
}

// DualSense (PS5 kumandası) pil durumu. Kaynak: Linux hid-playstation.c.
// Bluetooth tam rapor 0x31: durum baytı 54; USB rapor 0x01 (64 bayt): durum baytı 53.
// Alt yarı seviye 0-10 (% = seviye*10+5, en fazla 100); üst yarı 0 pilde, 1 şarj oluyor, 2 dolu (kablo takılı), diğerleri hata.
static class DualSense
{
    public static bool Pil(byte[] r, int n, out int yuzde, out bool sarj)
    {
        yuzde = -1; sarj = false;
        int konum = r[0] == 0x31 ? 54 : (r[0] == 0x01 && n >= 54) ? 53 : -1;
        if (konum < 0 || n <= konum) return false;
        int durum = r[konum] >> 4, seviye = r[konum] & 0x0F;
        if (durum > 2 || seviye > 10) return false;
        yuzde = Math.Min(seviye * 10 + 5, 100);
        sarj = durum != 0;
        return true;
    }
}

class Reading
{
    public int Percent = -1;
    public bool Charging;
    public bool Asleep;        // klavye "kapalı/uykuda" bildirdi
    public bool Connected;     // alıcı takılı
    public DateTime When = DateTime.MinValue;
    public DateTime SettleUntil = DateTime.MinValue;
}

class App : ApplicationContext
{
    const string RunKey = @"Software\Microsoft\Windows\CurrentVersion\Run";
    const string RunName = "PilGostergesi";

    // Oluşturma sırası Windows'taki ikon kimliğini (1,2,3,4) belirler; sayı ikonları önce kalmalı
    // ki kullanıcının görev çubuğundaki yerleşimi korunsun.
    readonly NotifyIcon mouseIcon = new NotifyIcon();
    readonly NotifyIcon kbIcon = new NotifyIcon();
    readonly NotifyIcon mouseGlyph = new NotifyIcon();
    readonly NotifyIcon kbGlyph = new NotifyIcon();
    // Kulaklık simgeleri dört simgeden sonra oluşturulur (kimlik 5, 6); yalnızca pili okunan kulaklık varken görünür.
    readonly NotifyIcon headIcon = new NotifyIcon();
    readonly NotifyIcon headGlyph = new NotifyIcon();
    // PS kumandası simgeleri (kimlik 7, 8); yalnızca kumanda bağlıyken görünür.
    readonly NotifyIcon padIcon = new NotifyIcon();
    readonly NotifyIcon padGlyph = new NotifyIcon();
    readonly Reading pad = new Reading();
    readonly Reading mouse = new Reading();
    readonly Reading kb = new Reading();
    readonly object gate = new object();
    readonly AutoResetEvent kbPollNow = new AutoResetEvent(false);
    readonly AutoResetEvent scanNow = new AutoResetEvent(false);
    List<CihazKaydi> btPilli = new List<CihazKaydi>();   // son taramada Windows pili okunan cihazlar (gate altında)
    SynchronizationContext ui;
    string balonHedef;   // bildirime tıklanınca açılacak dosya/klasör
    readonly System.Windows.Forms.Timer timer = new System.Windows.Forms.Timer();
    ToolStripMenuItem autoStart;

    public App()
    {
        var menu = new ContextMenuStrip();
        autoStart = new ToolStripMenuItem("Windows ile başlat", null, delegate { ToggleAutoStart(); });
        autoStart.Checked = IsAutoStart();
        menu.Items.Add(new ToolStripMenuItem("Şimdi yenile", null, delegate { kbPollNow.Set(); scanNow.Set(); }));
        menu.Items.Add(new ToolStripMenuItem("Raporu aç", null, delegate { RaporuAc(); }));
        menu.Items.Add(new ToolStripMenuItem("Rapor klasörünü göster", null, delegate { KlasoruGoster(); }));
        menu.Items.Add(autoStart);
        menu.Items.Add(new ToolStripSeparator());
        menu.Items.Add(new ToolStripMenuItem("Çıkış", null, delegate { Quit(); }));

        foreach (var ni in new[] { kbIcon, mouseIcon, kbGlyph, mouseGlyph }) { ni.ContextMenuStrip = menu; ni.Visible = true; }
        foreach (var ni in new[] { headIcon, headGlyph, padIcon, padGlyph }) { ni.ContextMenuStrip = menu; ni.Visible = false; }

        Start(MouseLoop);
        Start(KeyboardLoop);
        Start(PadLoop);

        ui = SynchronizationContext.Current ?? new WindowsFormsSynchronizationContext();
        kbIcon.BalloonTipClicked += delegate { if (balonHedef != null) Ac(balonHedef); };
        Start(ScanLoop);

        timer.Interval = 2000;
        timer.Tick += delegate { UpdateIcons(); };
        timer.Start();
        UpdateIcons();
    }

    static void Start(ThreadStart f) { var t = new Thread(f); t.IsBackground = true; t.Start(); }

    // ---------------- Mouse ----------------
    void MouseLoop()
    {
        var buf = new byte[64];
        while (true)
        {
            string path = Hid.Find("vid_093a&pid_522c&mi_03", "vid_093a&pid_622c&mi_03");
            if (path == null) { lock (gate) mouse.Connected = false; Thread.Sleep(5000); continue; }
            using (var h = Hid.Open(path, false))
            {
                if (!h.IsInvalid)
                {
                    lock (gate) mouse.Connected = true;
                    try
                    {
                        using (var fs = new FileStream(h, FileAccess.Read, 64, false))
                        {
                            int n;
                            while ((n = fs.Read(buf, 0, buf.Length)) > 0)
                            {
                                if (n < 2 || buf[0] != 0x09) continue;
                                int b = buf[1];
                                if (b >= 1 && b <= 100) Set(mouse, b, false);
                                else if (b >= 129 && b <= 228) Set(mouse, b - 128, true);
                            }
                        }
                    }
                    catch (Exception) { }
                }
            }
            lock (gate) mouse.Connected = false;
            Thread.Sleep(2000);
        }
    }

    // ---------------- PS kumandası (DualSense) ----------------
    void PadLoop()
    {
        while (true)
        {
            string path = Hid.Find("vid_054c&pid_0ce6", "vid&0002054c_pid&0ce6", "vid_054c&pid_0df2", "vid&0002054c_pid&0df2");
            if (path == null) { lock (gate) pad.Connected = false; Thread.Sleep(5000); continue; }
            using (var h = Hid.Open(path, false))
            {
                if (!h.IsInvalid)
                {
                    HidArayuz a = null;
                    try { a = Hid.ArayuzOku(path, h); } catch (Exception) { }
                    int giris = a != null && a.GirisUz > 0 ? a.GirisUz : 78;
                    // Bluetooth'ta kumanda pil içermeyen kısa raporla başlar; kalibrasyon (feature 0x05)
                    // okunduğunda pil içeren tam rapora (0x31) geçer. Steam/DS4Windows da aynısını yapar.
                    if (Cihaz.BaglantiTuru(path) == Baglanti.BtClassic && a != null && a.FeatureUz > 0)
                        Hid.Feature(h, 0x05, a.FeatureUz);
                    lock (gate) pad.Connected = true;
                    try
                    {
                        using (var fs = new FileStream(h, FileAccess.Read, giris, false))
                        {
                            var buf = new byte[giris];
                            int n, pct; bool sarj;
                            while ((n = fs.Read(buf, 0, buf.Length)) > 0)
                                if (DualSense.Pil(buf, n, out pct, out sarj)) Set(pad, pct, sarj);
                        }
                    }
                    catch (Exception) { }
                }
            }
            lock (gate) { pad.Connected = false; pad.Percent = -1; }
            Thread.Sleep(2000);
        }
    }

    // ---------------- Klavye ----------------
    static byte[] Frame(byte cmd, byte arg)
    {
        var f = new byte[20]; f[0] = 0x13; f[1] = cmd; f[2] = arg;
        int s = 0; for (int i = 0; i < 19; i++) s += f[i];
        f[19] = (byte)s; return f;
    }

    void KeyboardLoop()
    {
        while (true)
        {
            string path = Hid.Find("vid_3554&pid_fa09&mi_01&col01");
            if (path == null) { lock (gate) kb.Connected = false; Thread.Sleep(5000); continue; }
            using (var rh = Hid.Open(path, false))
            using (var wh = Hid.Open(path, true))
            {
                if (rh.IsInvalid || wh.IsInvalid) { Thread.Sleep(5000); continue; }
                lock (gate) kb.Connected = true;

                // Okuyucu: alıcıdan gelen her 0x13 çerçevesini işler (sorgu yanıtı veya klavyenin itmesi).
                var done = new ManualResetEvent(false);
                var reader = new Thread(delegate ()
                {
                    var buf = new byte[64];
                    try
                    {
                        using (var fs = new FileStream(rh, FileAccess.Read, 64, false))
                        {
                            int n;
                            while ((n = fs.Read(buf, 0, buf.Length)) > 0) ParseKeyboard(buf, n);
                        }
                    }
                    catch (Exception) { }
                    done.Set();
                });
                reader.IsBackground = true; reader.Start();

                // Sorgulayıcı: oturum + pil sorgusu, 15 sn'de bir (ya da "Şimdi yenile" ile).
                var requests = new[] { Frame(0x05, 0x01), Frame(0x4A, 0x01), Frame(0x4A, 0x00) };
                using (var ws = new FileStream(wh, FileAccess.Write, 20, false))
                {
                    while (!done.WaitOne(0))
                    {
                        foreach (var r in requests)
                        {
                            try { ws.Write(r, 0, r.Length); ws.Flush(); }
                            catch (Exception) { Hid.HidD_SetOutputReport(wh, r, r.Length); }
                        }
                        WaitHandle.WaitAny(new WaitHandle[] { done, kbPollNow }, 15000);
                    }
                }
            }
            lock (gate) kb.Connected = false;
            Thread.Sleep(2000);
        }
    }

    void ParseKeyboard(byte[] f, int n)
    {
        if (n < 20 || f[0] != 0x13) return;
        int s = 0; for (int i = 0; i < 19; i++) s += f[i];
        if ((byte)s != f[19]) return;

        int level = -1, flags = 0;
        if ((f[1] & 0x7F) == 0x4A && f[2] == 0x01 && f[3] == 0x00 && f[4] == 0x02) { level = f[5]; flags = f[6]; }
        else if (f[1] == 0x0A && f[2] == 0x01 && f[4] == 0x04 && f[5] == 0x05) { level = f[6]; flags = f[7]; }
        else if (f[1] == 0x0A && f[2] == 0x01 && f[4] == 0x04 && f[5] == 0x02)
        {
            lock (gate) kb.Asleep = f[6] == 0x00;
            return;
        }
        if (level < 1 || level > 100) return;
        // Bu klavyede (gözlem): kablo takılınca durum 0x11, sonra 0x10; pilde 0x01.
        Set(kb, level, (flags & 0xF0) != 0);
    }

    void Set(Reading r, int pct, bool charging)
    {
        lock (gate)
        {
            // Şarjdayken klavye voltaja göre ~%100 bildirir; kablo çıkınca değer ~1 dk'da
            // gerçek seviyeye iner. Bu süreyi "dengeleniyor" olarak işaretle.
            if (r.Charging && !charging) r.SettleUntil = DateTime.Now.AddMinutes(2);
            r.Percent = pct; r.Charging = charging; r.Asleep = false; r.When = DateTime.Now;
        }
    }

    // ---------------- Arayüz ----------------
    void UpdateIcons()
    {
        Reading m, k;
        lock (gate) { m = Copy(mouse); k = Copy(kb); }
        List<CihazKaydi> pilli;
        lock (gate) pilli = btPilli;

        // Aula/Compx alıcısı yoksa, Windows'un pilini bildirdiği Bluetooth mouse/klavye gösterilir.
        var btMouse = m.Connected ? null : Cihaz.Sec(pilli, CihazTuru.Mouse);
        if (btMouse != null) SetBtIcon(mouseIcon, mouseGlyph, "Mouse", new[] { btMouse }, CihazTuru.Mouse);
        else SetIcon(mouseIcon, mouseGlyph, "Mouse", m, false);
        var btKb = k.Connected ? null : Cihaz.Sec(pilli, CihazTuru.Klavye);
        if (btKb != null) SetBtIcon(kbIcon, kbGlyph, "Klavye", new[] { btKb }, CihazTuru.Klavye);
        else SetIcon(kbIcon, kbGlyph, "Klavye", k, true);

        Reading ps;
        lock (gate) ps = Copy(pad);
        if (!ps.Connected) { padIcon.Visible = false; padGlyph.Visible = false; }
        else
        {
            string tip = ps.Percent < 0 ? "PS kumanda: bekleniyor"
                : "PS kumanda: %" + ps.Percent + (ps.Charging ? (ps.Percent >= 100 ? " (dolu)" : " (şarj oluyor)") : "");
            padIcon.Text = tip; padGlyph.Text = tip;
            Replace(padIcon, Draw(ps.Percent, ps.Charging, CihazTuru.Kumanda, false));
            Replace(padGlyph, Glyph(CihazTuru.Kumanda, ps.Percent < 0));
            padIcon.Visible = true; padGlyph.Visible = true;
        }

        var kulakliklar = pilli.FindAll(delegate (CihazKaydi c) { return (c.Tur & CihazTuru.Kulaklik) != 0; });
        if (kulakliklar.Count == 0) { headIcon.Visible = false; headGlyph.Visible = false; }
        else
        {
            var secili = Cihaz.Sec(kulakliklar, CihazTuru.Kulaklik);
            kulakliklar.Remove(secili); kulakliklar.Insert(0, secili);
            SetBtIcon(headIcon, headGlyph, "Kulaklık", kulakliklar, CihazTuru.Kulaklik);
            headIcon.Visible = true; headGlyph.Visible = true;
        }
    }

    // 16x16 cihaz sembolleri ('#' = dolu piksel)
    static readonly string[] MouseShape = {
        "................",
        "......####......",
        "....##.#..##....",
        "...#...#...#....",
        "...#...#...#....",
        "...#########....",
        "...#.......#....",
        "...#.......#....",
        "...#.......#....",
        "...#.......#....",
        "...#.......#....",
        "....#.....#.....",
        ".....#####......",
        "................",
        "................",
        "................" };
    static readonly string[] PadShape = {
        "................",
        "................",
        "................",
        "...##......##...",
        "..#..######..#..",
        ".#............#.",
        ".#..#......#..#.",
        ".#.###....#.#.#.",
        ".#..#......#..#.",
        ".#............#.",
        ".#....####....#.",
        ".#...#....#...#.",
        "..###......###..",
        "................",
        "................",
        "................" };
    static readonly string[] HeadsetShape = {
        "................",
        ".....######.....",
        "....#......#....",
        "...#........#...",
        "..#..........#..",
        "..#..........#..",
        "..#..........#..",
        ".###........###.",
        ".###........###.",
        ".###........###.",
        ".###........###.",
        ".###........###.",
        "................",
        "................",
        "................",
        "................" };
    static readonly string[] KeyboardShape = {
        "................",
        "................",
        "................",
        "................",
        "################",
        "#..............#",
        "#.#.#.#.#.#.#..#",
        "#..............#",
        "#.#.#.#.#.#.#..#",
        "#..............#",
        "#..#########.#.#",
        "#..............#",
        "################",
        "................",
        "................",
        "................" };

    // Sembol PNG'si: exe yanındaki ikonlar\<ad>.png (yüksek DPI'da <ad>@2x.png). Yoksa null.
    static readonly Dictionary<string, Bitmap> pngCache = new Dictionary<string, Bitmap>();
    static Bitmap LoadPng(string name, int s)
    {
        string key = name + "|" + s;
        Bitmap b;
        if (pngCache.TryGetValue(key, out b)) return b;
        string dir = Path.Combine(Path.GetDirectoryName(Application.ExecutablePath), "ikonlar");
        string p2 = Path.Combine(dir, name + "@2x.png"), p1 = Path.Combine(dir, name + ".png");
        string path = s > 16 && File.Exists(p2) ? p2 : File.Exists(p1) ? p1 : File.Exists(p2) ? p2 : null;
        if (path != null)
        {
            try { using (var fs = File.OpenRead(path)) b = new Bitmap(fs); } // dosyayı kilitlemeden oku
            catch (Exception) { b = null; }
        }
        pngCache[key] = b;
        return b;
    }

    static Icon DrawGlyph(string pngName, string[] shape, bool dim)
    {
        int s = SystemInformation.SmallIconSize.Width; if (s < 16) s = 16;
        using (var bmp = new Bitmap(s, s))
        using (var g = Graphics.FromImage(bmp))
        {
            g.Clear(Color.Transparent);
            var png = LoadPng(pngName, s);
            if (png != null)
            {
                // Uykudayken griye çek (renkleri %55'e indir).
                var cm = new System.Drawing.Imaging.ColorMatrix();
                float k = dim ? 0.55f : 1f;
                cm.Matrix00 = k; cm.Matrix11 = k; cm.Matrix22 = k;
                using (var ia = new System.Drawing.Imaging.ImageAttributes())
                {
                    ia.SetColorMatrix(cm);
                    g.InterpolationMode = png.Width == s ? InterpolationMode.NearestNeighbor : InterpolationMode.HighQualityBicubic;
                    g.PixelOffsetMode = PixelOffsetMode.Half;
                    g.DrawImage(png, new Rectangle(0, 0, s, s), 0, 0, png.Width, png.Height, GraphicsUnit.Pixel, ia);
                }
            }
            else
            {
                // PNG yoksa yedek: piksel çizim
                int u = Math.Max(1, s / 16), o = (s - 16 * u) / 2;
                using (var br = new SolidBrush(dim ? Color.FromArgb(150, 150, 150) : Color.White))
                    for (int y = 0; y < 16; y++)
                        for (int x = 0; x < 16; x++)
                            if (shape[y][x] == '#') g.FillRectangle(br, o + x * u, o + y * u, u, u);
            }
            return Icon.FromHandle(bmp.GetHicon());
        }
    }

    static void Replace(NotifyIcon ni, Icon icon)
    {
        var old = ni.Icon;
        ni.Icon = icon;
        if (old != null) { DestroyIcon(old.Handle); old.Dispose(); }
    }

    static Reading Copy(Reading r)
    {
        return new Reading { Percent = r.Percent, Charging = r.Charging, Asleep = r.Asleep, Connected = r.Connected, When = r.When, SettleUntil = r.SettleUntil };
    }

    // Windows'tan pili okunan cihaz(lar): ilki simgede, hepsi tooltip'te. Şarj bilgisi Windows'tan gelmez.
    void SetBtIcon(NotifyIcon ni, NotifyIcon glyph, string name, IList<CihazKaydi> cihazlar, CihazTuru tur)
    {
        var satirlar = new List<string>();
        foreach (var c in cihazlar)
        {
            string ad = c.VerilenAd.Length > 0 ? c.VerilenAd : c.Urun.Length > 0 ? c.Urun : c.Kimlik;
            satirlar.Add(name + " (" + ad + "): %" + c.Pil);
        }
        string tip = string.Join("\n", satirlar.ToArray());
        ni.Text = tip.Length > 63 ? tip.Substring(0, 63) : tip;
        glyph.Text = ni.Text;
        Replace(ni, Draw(cihazlar[0].Pil, false, tur, false));
        Replace(glyph, Glyph(tur, false));
    }

    static Icon Glyph(CihazTuru tur, bool dim)
    {
        if (tur == CihazTuru.Kulaklik) return DrawGlyph("kulaklik", HeadsetShape, dim);
        if (tur == CihazTuru.Kumanda) return DrawGlyph("kumanda", PadShape, dim);
        if (tur == CihazTuru.Klavye) return DrawGlyph("klavye", KeyboardShape, dim);
        return DrawGlyph("mouse", MouseShape, dim);
    }

    void SetIcon(NotifyIcon ni, NotifyIcon glyph, string name, Reading r, bool keyboard)
    {
        string tip;
        bool stale = r.Percent >= 0 && (DateTime.Now - r.When).TotalMinutes > (keyboard ? 3 : 1);
        if (!r.Connected && r.Percent < 0) tip = name + ": alıcı bulunamadı";
        else if (r.Percent < 0) tip = name + (keyboard ? ": yanıt bekleniyor (bir tuşa bas)" : ": bekleniyor (mouse'u oynat)");
        else
        {
            tip = name + ": %" + r.Percent + (r.Charging ? " (şarj oluyor)" : "");
            if (!r.Charging && DateTime.Now < r.SettleUntil) tip += "\nşarj sonrası dengeleniyor";
            if (r.Asleep || stale) tip += "\nuykuda, son okuma " + r.When.ToString("HH:mm");
        }
        ni.Text = tip.Length > 63 ? tip.Substring(0, 63) : tip;
        glyph.Text = ni.Text;

        bool dim = r.Asleep || stale;
        var tur = keyboard ? CihazTuru.Klavye : CihazTuru.Mouse;
        Replace(ni, Draw(r.Percent, r.Charging, tur, dim));
        Replace(glyph, Glyph(tur, r.Percent < 0 || dim));
    }

    [DllImport("user32.dll")] static extern bool DestroyIcon(IntPtr h);

    static Icon Draw(int pct, bool charging, CihazTuru tur, bool dim)
    {
        int s = SystemInformation.SmallIconSize.Width; if (s < 16) s = 16;
        using (var bmp = new Bitmap(s, s))
        using (var g = Graphics.FromImage(bmp))
        {
            // 16 px'de yumuşatılmış yazı şeffaf zeminde kırık görünür; ızgaraya oturan
            // Tahoma Bold keskin kalır. Şekiller de tam piksele çizilir.
            g.SmoothingMode = SmoothingMode.None;
            g.TextRenderingHint = TextRenderingHint.SingleBitPerPixelGridFit;
            g.Clear(Color.Transparent);

            Color c = pct < 0 ? Color.Gray
                    : charging ? Color.FromArgb(60, 170, 255)
                    : pct <= 20 ? Color.FromArgb(235, 70, 60)
                    : pct <= 40 ? Color.FromArgb(240, 180, 40)
                    : Color.FromArgb(70, 200, 110);
            if (dim) c = Color.FromArgb(150, c);

            // Alt kısımda şarj çubuğu: soluk zemin tam uzunluğu, renkli kısım şarj seviyesini gösterir.
            // Cihaz türü yanındaki sembol simgesinden belli.
            int u = Math.Max(1, s / 16);
            int barH = 2 * u, barY = s - barH - u, barW = s - 2 * u;
            using (var zemin = new SolidBrush(Color.FromArgb(dim ? 45 : 70, 255, 255, 255)))
                g.FillRectangle(zemin, u, barY, barW, barH);
            int dolu = Cizim.Doluluk(pct, barW, u);
            if (dolu > 0)
                using (var br = new SolidBrush(c))
                    g.FillRectangle(br, u, barY, dolu, barH);

            string txt = pct < 0 ? "?" : pct >= 100 ? "F" : pct.ToString();
            using (var f = new Font("Tahoma", 10.5f * u, FontStyle.Bold, GraphicsUnit.Pixel))
            using (var tb = new SolidBrush(dim ? Color.FromArgb(170, 170, 170) : (charging ? Color.FromArgb(120, 200, 255) : Color.White)))
            {
                var sz = g.MeasureString(txt, f, PointF.Empty, StringFormat.GenericTypographic);
                float x = (float)Math.Round((s - sz.Width) / 2f);
                float y = (float)Math.Round((barY - sz.Height) / 2f);
                g.DrawString(txt, f, tb, x, y, StringFormat.GenericTypographic);
            }
            return Icon.FromHandle(bmp.GetHicon());
        }
    }

    bool IsAutoStart()
    {
        using (var k = Registry.CurrentUser.OpenSubKey(RunKey))
            return k != null && k.GetValue(RunName) != null;
    }

    void ToggleAutoStart()
    {
        using (var k = Registry.CurrentUser.CreateSubKey(RunKey))
        {
            if (IsAutoStart()) k.DeleteValue(RunName, false);
            else k.SetValue(RunName, "\"" + Application.ExecutablePath + "\"");
        }
        autoStart.Checked = IsAutoStart();
    }

    void Quit()
    {
        mouseIcon.Visible = false; kbIcon.Visible = false; mouseGlyph.Visible = false; kbGlyph.Visible = false;
        headIcon.Visible = false; headGlyph.Visible = false; padIcon.Visible = false; padGlyph.Visible = false;
        ExitThread();
        Environment.Exit(0);
    }

    // ---------------- Tanınmayan cihaz taraması ----------------
    static string RaporKlasoru()
    {
        return Rapor.Klasor(Path.GetDirectoryName(Application.ExecutablePath), Rapor.Yazilabilir);
    }

    static string CihazAdi(CihazKaydi c)
    {
        string ad = (c.Uretici + " " + c.Urun).Trim();
        return ad.Length > 0 ? ad : c.VerilenAd.Length > 0 ? c.VerilenAd : c.Kimlik;
    }

    void ScanLoop()
    {
        var onceki = new List<string>();
        while (true)
        {
            try { TaraBirKez(onceki); } catch (Exception) { }
            WaitHandle.WaitAny(new WaitHandle[] { scanNow }, 30000);
        }
    }

    void TaraBirKez(List<string> onceki)
    {
        var liste = Cihaz.Esle(Hid.Tara(), Bt.Tara());
        var pilli = liste.FindAll(delegate (CihazKaydi c) { return c.Pil >= 0; });
        lock (gate) btPilli = pilli;

        var tanimsiz = liste.FindAll(Cihaz.Tanimsiz);
        var simdi = tanimsiz.ConvertAll(delegate (CihazKaydi c) { return c.Kimlik; });
        var yeni = Cihaz.YeniGelenler(onceki, simdi);
        onceki.Clear(); onceki.AddRange(simdi);
        if (yeni.Count == 0) return;

        string dir = RaporKlasoru();
        Directory.CreateDirectory(dir);
        var adlar = new List<string>();
        string sonYol = null;
        foreach (var c in tanimsiz)
        {
            if (!yeni.Contains(c.Kimlik)) continue;
            try
            {
                if (RaporYaz(dir, c, Hid.OrnekAl(c, 10000)))
                {
                    adlar.Add(CihazAdi(c));
                    sonYol = Path.Combine(dir, Rapor.DosyaAdi(c));
                }
            }
            catch (Exception) { }
        }
        if (adlar.Count == 0) return;
        string hedef = adlar.Count == 1 ? sonYol : dir;
        string metin = Rapor.BildirimMetni(adlar);
        ui.Post(delegate
        {
            balonHedef = hedef;
            kbIcon.ShowBalloonTip(10000, "Pil Göstergesi", metin, ToolTipIcon.Info);
        }, null);
    }

    static void Ac(string yol)
    {
        try { System.Diagnostics.Process.Start(yol); } catch (Exception) { }
    }

    void RaporuAc()
    {
        string y = Rapor.AcilacakYol(RaporKlasoru());
        if (y == null) MessageBox.Show("Henüz tanınmayan cihaz yok.", "Pil Göstergesi");
        else Ac(y);
    }

    void KlasoruGoster()
    {
        string dir = RaporKlasoru();
        try
        {
            Directory.CreateDirectory(dir);
            System.Diagnostics.Process.Start("explorer.exe", "\"" + dir + "\"");
        }
        catch (Exception) { }
    }

    // Gizli doğrulama modu: tray açmadan tüm USB/BT cihazları (tanıdıklar dahil) rapora yazar ve çıkar.
    static void TaraHepsi()
    {
        var liste = Cihaz.Esle(Hid.Tara(), Bt.Tara());
        string dir = Rapor.Klasor(Path.GetDirectoryName(Application.ExecutablePath), Rapor.Yazilabilir);
        Directory.CreateDirectory(dir);
        var isler = new List<Thread>();
        foreach (var c in liste)
        {
            var cc = c;
            var t = new Thread(delegate () { RaporYaz(dir, cc, Hid.OrnekAl(cc, 10000)); });
            t.IsBackground = true; t.Start(); isler.Add(t);
        }
        foreach (var t in isler) t.Join(20000);
    }

    // Raporu yazar; dosya yeni oluşturulduysa true döner.
    static bool RaporYaz(string dir, CihazKaydi c, string ornek)
    {
        string yol = Path.Combine(dir, Rapor.DosyaAdi(c));
        bool yeni = !File.Exists(yol);
        string mevcut = yeni ? null : File.ReadAllText(yol, System.Text.Encoding.UTF8);
        File.WriteAllText(yol, Rapor.Birlestir(mevcut, Rapor.Govde(c), ornek, DateTime.Now), new System.Text.UTF8Encoding(true));
        return yeni;
    }

    [STAThread]
    static void Main()
    {
        if (Array.IndexOf(Environment.GetCommandLineArgs(), "/tara-hepsi") > 0) { TaraHepsi(); return; }
        bool created;
        using (new Mutex(true, "PilGostergesi_tek", out created))
        {
            if (!created) return;
            Application.EnableVisualStyles();
            Application.Run(new App());
        }
    }
}
