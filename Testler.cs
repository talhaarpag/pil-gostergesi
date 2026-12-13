// Pil Göstergesi birim testleri. Çalıştırma: test.bat
using System;
using System.Collections.Generic;
using System.IO;
using System.Text.RegularExpressions;

static class Testler
{
    static int hata, toplam;

    static void Esit(object beklenen, object gercek, string ad)
    {
        toplam++;
        if (!Equals(beklenen, gercek))
        {
            hata++;
            Console.WriteLine("HATA " + ad + ": beklenen <" + beklenen + ">, gelen <" + gercek + ">");
        }
    }

    static void Dogru(bool kosul, string ad)
    {
        toplam++;
        if (!kosul) { hata++; Console.WriteLine("HATA " + ad); }
    }

    static int Main()
    {
        Console.OutputEncoding = System.Text.Encoding.UTF8;
        YolTestleri();
        TurTestleri();
        RaporTestleri();
        EsleTestleri();
        YeniTestleri();
        SecTestleri();
        DualSenseTestleri();
        CubukTestleri();
        Console.WriteLine(hata == 0 ? "TAMAM (" + toplam + " test)" : "HATA: " + hata + " / " + toplam);
        return hata;
    }

    static void YolTestleri()
    {
        Esit(Baglanti.Usb, Cihaz.BaglantiTuru(@"\\?\hid#vid_3554&pid_fa09&mi_01&col01#7&1a2b&0&0000#{4d1e55b2-f16f-11cf-88cb-001111000030}"), "usb");
        Esit(Baglanti.BtClassic, Cihaz.BaglantiTuru(@"\\?\hid#{00001124-0000-1000-8000-00805f9b34fb}_vid&0002046d_pid&b342&col01#8&2c&0&0000#{4d1e55b2-f16f-11cf-88cb-001111000030}"), "bt classic");
        Esit(Baglanti.BtLe, Cihaz.BaglantiTuru(@"\\?\hid#{00001812-0000-1000-8000-00805f9b34fb}_dev_vid&02046d_pid&b023_rev&0007_c1a3f5d2e8b9&col01#9&3d&0&0000#{4d1e55b2-f16f-11cf-88cb-001111000030}"), "bt le");
        Esit(Baglanti.Dahili, Cihaz.BaglantiTuru(@"\\?\hid#elan0732&col02#5&3a&0&0000#{4d1e55b2-f16f-11cf-88cb-001111000030}"), "i2c touchpad");
        Esit(Baglanti.Dahili, Cihaz.BaglantiTuru(@"\\?\hid#converteddevice&col01#5&1f&0&0000#{4d1e55b2-f16f-11cf-88cb-001111000030}"), "ps2 dönüştürülmüş");
        ushort v, p;
        Dogru(Cihaz.VidPid(@"\\?\hid#vid_3554&pid_fa09&mi_01#x", out v, out p) && v == 0x3554 && p == 0xFA09, "usb vid/pid");
        Dogru(Cihaz.VidPid(@"\\?\hid#{00001124-0000-1000-8000-00805f9b34fb}_vid&0002046d_pid&b342#x", out v, out p) && v == 0x046D && p == 0xB342, "bt classic vid/pid");
        Dogru(Cihaz.VidPid(@"\\?\hid#{00001812-0000-1000-8000-00805f9b34fb}_dev_vid&02046d_pid&b023_rev&0007#x", out v, out p) && v == 0x046D && p == 0xB023, "bt le vid/pid");
        Dogru(Cihaz.VidPid(@"BTHENUM\{0000111e-0000-1000-8000-00805f9b34fb}_VID&0001054c_PID&0d58", out v, out p) && v == 0x054C && p == 0x0D58, "bthenum donanım kimliği");
        Dogru(!Cihaz.VidPid(@"\\?\hid#elan0732&col02#x", out v, out p), "vid yok");
        Dogru(Cihaz.Tanidik(0x3554, 0xFA09) && Cihaz.Tanidik(0x093A, 0x522C) && Cihaz.Tanidik(0x093A, 0x622C), "tanıdıklar");
        Dogru(!Cihaz.Tanidik(0x046D, 0xB342), "tanıdık değil");
        // USB'ye bağlı dahili laptop klavyesi (ITE 048D:C986) Windows'ta bilgisayarın kapsayıcısında durur.
        Dogru(Cihaz.BilgisayarinParcasi(new Guid("00000000-0000-0000-ffff-ffffffffffff")), "dahili kapsayıcı");
        Dogru(!Cihaz.BilgisayarinParcasi(new Guid("9B435CA9-47AD-5C06-8BD2-47975DAD07A6")), "harici kapsayıcı");
        Dogru(!Cihaz.BilgisayarinParcasi(Guid.Empty), "kapsayıcı bilinmiyor");
    }

    static void TurTestleri()
    {
        Esit(CihazTuru.Mouse | CihazTuru.Klavye, Cihaz.HidTuru(new[] { new Usage(1, 2), new Usage(1, 6), new Usage(0xFF02, 2) }, false), "kombo alıcı");
        Esit(CihazTuru.Kulaklik, Cihaz.HidTuru(new[] { new Usage(0x0C, 1), new Usage(0x0B, 5) }, false), "telefon sayfası");
        Esit(CihazTuru.Kulaklik, Cihaz.HidTuru(new[] { new Usage(0x0C, 1) }, true), "ses arayüzlü");
        Esit(CihazTuru.Yok, Cihaz.HidTuru(new[] { new Usage(0x0C, 1) }, false), "yalnız tüketici");
        Esit(CihazTuru.Kulaklik, Cihaz.CodTuru(0x240404), "cod kulaklık");
        Esit(CihazTuru.Klavye, Cihaz.CodTuru(0x002540), "cod klavye");
        Esit(CihazTuru.Mouse, Cihaz.CodTuru(0x002580), "cod mouse");
        Esit(CihazTuru.Klavye | CihazTuru.Mouse, Cihaz.CodTuru(0x0025C0), "cod kombo");
        Esit(CihazTuru.Kulaklik, Cihaz.ServisTuru(new[] { new Guid("0000111e-0000-1000-8000-00805f9b34fb") }), "hfp");
        Esit(CihazTuru.Yok, Cihaz.ServisTuru(new[] { new Guid("00001124-0000-1000-8000-00805f9b34fb") }), "yalnız hid servisi");
        Dogru(!Cihaz.OrnekAlinabilir(0x01) && !Cihaz.OrnekAlinabilir(0x0C) && Cihaz.OrnekAlinabilir(0xFF00) && Cihaz.OrnekAlinabilir(0xFF05), "örnek kanalı");
        var aula = new CihazKaydi { Vid = 0x3554, Pid = 0xFA09, VidVar = true, Bag = Baglanti.Usb, Tur = CihazTuru.Mouse | CihazTuru.Klavye };
        Dogru(!Cihaz.Tanimsiz(aula), "compx tanıdık");
        var logi = new CihazKaydi { Vid = 0x046D, Pid = 0xC547, VidVar = true, Bag = Baglanti.Usb, Tur = CihazTuru.Mouse };
        Dogru(Cihaz.Tanimsiz(logi), "logitech tanımsız");
        Esit("046D-C547", Cihaz.Kimlik(logi), "usb kimlik");
        logi.Pil = 70; Dogru(!Cihaz.Tanimsiz(logi), "windows pili varsa tanınan");
        Dogru(!Cihaz.Tanimsiz(new CihazKaydi { Bag = Baglanti.Dahili, Tur = CihazTuru.Mouse }), "dahili touchpad");
        Dogru(!Cihaz.Tanimsiz(new CihazKaydi { Vid = 1, Pid = 2, VidVar = true, Bag = Baglanti.Usb, Tur = CihazTuru.Yok }), "türsüz cihaz");
        Esit("BT-E8B9", Cihaz.Kimlik(new CihazKaydi { MacSon2 = "E8B9" }), "bt kimlik");
    }

    static void RaporTestleri()
    {
        var c = new CihazKaydi { Vid = 0x046D, Pid = 0xC547, VidVar = true, Bag = Baglanti.Usb, Tur = CihazTuru.Mouse, Uretici = "Logitech", Urun = "USB Receiver" };
        c.Kimlik = Cihaz.Kimlik(c);
        Esit("Logitech USB Receiver_046D-C547.txt", Rapor.DosyaAdi(c), "dosya adı");
        c.Urun = "G Pro: \"X\" / Wireless?";
        Esit("Logitech G Pro X  Wireless_046D-C547.txt", Rapor.DosyaAdi(c), "geçersiz karakter");
        c.Urun = new string('a', 100);
        Dogru(Rapor.DosyaAdi(c).Length <= 60 + "_046D-C547.txt".Length, "uzun ad");
        c.Uretici = ""; c.Urun = "";
        Esit("046D-C547.txt", Rapor.DosyaAdi(c), "adsız");

        var bt = new CihazKaydi { MacSon2 = "E8B9", VerilenAd = "Ahmet'in Kulaklığı", Bag = Baglanti.BtClassic, Tur = CihazTuru.Kulaklik };
        bt.Kimlik = Cihaz.Kimlik(bt);
        Dogru(!Rapor.DosyaAdi(bt).Contains("Ahmet"), "verilen ad dosya adında yok");
        Esit("BT-E8B9.txt", Rapor.DosyaAdi(bt), "bt dosya adı");
        Esit("E8B9", Rapor.MacSon2(0xC1A3F5D2E8B9UL), "mac son 2");

        string g = Rapor.Gizle(@"C:\Users\Ahmet\x _rev&0007_c1a3f5d2e8b9&col01 ahmet", "Ahmet", @"C:\Users\Ahmet");
        Dogru(!g.ToLowerInvariant().Contains("ahmet") && !g.Contains("c1a3f5d2") && g.Contains("e8b9"), "gizleme: " + g);

        string govde = Rapor.Govde(bt);
        Dogru(govde.Contains("Windows'taki adı: Ahmet'in Kulaklığı") && govde.Contains("Bağlantı: Bluetooth Classic") && govde.Contains("Tür: kulaklık"), "gövde");
        var kombo = new CihazKaydi { Vid = 0x1234, Pid = 0xABCD, VidVar = true, Bag = Baglanti.Usb, Tur = CihazTuru.Mouse | CihazTuru.Klavye };
        kombo.Kimlik = Cihaz.Kimlik(kombo);
        kombo.Arayuzler.Add(new HidArayuz { Yol = @"\\?\hid#vid_1234&pid_abcd&mi_02", Ust = new Usage(0xFF02, 0x0002), GirisUz = 20 });
        string kg = Rapor.Govde(kombo);
        Dogru(kg.Contains("VID/PID: 1234:ABCD") && kg.Contains("Tür: mouse+klavye") && kg.Contains("FF02:0002") && !kg.Contains("Windows'taki adı"), "kombo gövde");

        var t0 = new DateTime(2026, 12, 13, 10, 0, 0);
        string r = Rapor.Birlestir(null, "G", "o0", t0);
        for (int i = 1; i <= 5; i++) r = Rapor.Birlestir(r, "G" + i, "o" + i, t0.AddHours(i));
        Dogru(r.Contains("İlk görülme: 2026-12-13 10:00:00") && r.Contains("Son görülme: 2026-12-13 15:00:00"), "zamanlar");
        Dogru(!r.Contains("o0") && r.Contains("o1") && r.Contains("o5") && r.Contains("G5") && !r.Contains("G4"), "son 5 örnek, yeni gövde");
        Esit(5, Regex.Matches(r, "=== Örnek ").Count, "örnek sayısı");
        string r2 = Rapor.Birlestir(r, "G6", null, t0.AddHours(6));
        Esit(5, Regex.Matches(r2, "=== Örnek ").Count, "örneksiz güncelleme");

        Esit("Tanınmayan cihaz: Logitech USB Receiver. Bilgileri rapora kaydedildi.", Rapor.BildirimMetni(new[] { "Logitech USB Receiver" }), "bildirim tek");
        Esit("3 tanınmayan cihaz bulundu. Bilgileri rapora kaydedildi.", Rapor.BildirimMetni(new[] { "a", "b", "c" }), "bildirim çok");

        Esit(@"C:\x\rapor", Rapor.Klasor(@"C:\x", d => true), "exe yanı");
        Dogru(Rapor.Klasor(@"C:\Program Files\x", d => false).EndsWith(@"PilGostergesi\rapor"), "yazılamazsa localappdata");

        string tmp = Path.Combine(Path.GetTempPath(), "pg-test-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(tmp);
        try
        {
            Esit(null, Rapor.AcilacakYol(tmp), "rapor yok");
            Esit(null, Rapor.AcilacakYol(Path.Combine(tmp, "yok")), "klasör yok");
            string f1 = Path.Combine(tmp, "a.txt"); File.WriteAllText(f1, "x");
            Esit(f1, Rapor.AcilacakYol(tmp), "tek rapor");
            File.WriteAllText(Path.Combine(tmp, "b.txt"), "y");
            Esit(tmp, Rapor.AcilacakYol(tmp), "çok rapor");
        }
        finally { Directory.Delete(tmp, true); }
    }

    static void EsleTestleri()
    {
        var h = new CihazKaydi { Kimlik = "046D-B342", Bag = Baglanti.BtClassic, Tur = CihazTuru.Klavye, Urun = "K380" };
        h.Arayuzler.Add(new HidArayuz { Ust = new Usage(0xFF43, 0x0202) });
        var b1 = new CihazKaydi { Kimlik = "046D-B342", Bag = Baglanti.BtClassic, Pil = 60, VerilenAd = "Benim K380", MacSon2 = "AB12" };
        b1.Servisler.Add(new Guid("00001124-0000-1000-8000-00805f9b34fb"));
        var b2 = new CihazKaydi { Kimlik = "BT-E8B9", Tur = CihazTuru.Kulaklik, Pil = 80 };
        var l = Cihaz.Esle(new List<CihazKaydi> { h }, new List<CihazKaydi> { b1, b2 });
        Esit(2, l.Count, "eşleşme sayısı");
        Dogru(l[0].Pil == 60 && l[0].Arayuzler.Count == 1 && l[0].VerilenAd == "Benim K380" && l[0].MacSon2 == "AB12"
            && l[0].Servisler.Count == 1 && l[0].Tur == CihazTuru.Klavye && l[0].Urun == "K380", "birleşik");
        Dogru(l[1].Kimlik == "BT-E8B9" && l[1].Pil == 80, "eşsiz bt");
        var b3 = new CihazKaydi { Kimlik = "046D-B342", Tur = CihazTuru.Kulaklik };
        Esit(CihazTuru.Klavye | CihazTuru.Kulaklik, Cihaz.Esle(new List<CihazKaydi> { h }, new List<CihazKaydi> { b3 })[0].Tur, "tür birleşir");
    }

    static void YeniTestleri()
    {
        var y = Cihaz.YeniGelenler(new string[0], new[] { "A", "B" });
        Dogru(y.Count == 2, "ilk tur hepsi yeni");
        Esit(0, Cihaz.YeniGelenler(new[] { "A", "B" }, new[] { "A", "B" }).Count, "ikinci turda yeni yok");
        Esit(0, Cihaz.YeniGelenler(new[] { "A", "B" }, new[] { "A" }).Count, "çıkarılan yeni değil");
        var t = Cihaz.YeniGelenler(new[] { "A" }, new[] { "A", "B" });
        Dogru(t.Count == 1 && t[0] == "B", "tekrar takılan yeni");
    }

    static void SecTestleri()
    {
        var k1 = new CihazKaydi { Tur = CihazTuru.Kulaklik, Pil = 80 };
        var k2 = new CihazKaydi { Tur = CihazTuru.Kulaklik, Pil = 30 };
        var m = new CihazKaydi { Tur = CihazTuru.Mouse, Pil = 10 };
        Esit(k2, Cihaz.Sec(new[] { k1, k2, m }, CihazTuru.Kulaklik), "en düşük kulaklık");
        Esit(m, Cihaz.Sec(new[] { k1, m }, CihazTuru.Mouse), "mouse");
        Esit(null, Cihaz.Sec(new[] { k1 }, CihazTuru.Klavye), "yok");
        Esit(null, Cihaz.Sec(new CihazKaydi[0], CihazTuru.Kulaklik), "boş liste");
        var kombo = new CihazKaydi { Tur = CihazTuru.Mouse | CihazTuru.Klavye, Pil = 50 };
        Esit(kombo, Cihaz.Sec(new[] { kombo }, CihazTuru.Klavye), "kombo klavye sayılır");
    }

    static byte[] DsRapor(byte id, int uzunluk, int konum, byte durum)
    {
        var b = new byte[uzunluk]; b[0] = id; b[konum] = durum; return b;
    }

    static void CubukTestleri()
    {
        // 16 px simgede çubuk alanı 14 px (kenarlarda 1'er px). Dolu kısım şarjla orantılı.
        Esit(14, Cizim.Doluluk(100, 14, 1), "%100 tam");
        Esit(13, Cizim.Doluluk(95, 14, 1), "%95");
        Esit(6, Cizim.Doluluk(46, 14, 1), "%46 yarıya yakın");
        Esit(12, Cizim.Doluluk(84, 14, 1), "%84");
        Esit(1, Cizim.Doluluk(3, 14, 1), "%3 yine de görünür");
        Esit(0, Cizim.Doluluk(0, 14, 1), "%0 boş");
        Esit(0, Cizim.Doluluk(-1, 14, 1), "bilinmiyor boş");
        Esit(28, Cizim.Doluluk(100, 28, 2), "2x ölçek tam");
        Esit(2, Cizim.Doluluk(3, 28, 2), "2x ölçek en az 1 birim");
    }

    static void DualSenseTestleri()
    {
        int p; bool s;
        // Bluetooth tam rapor 0x31 (78 bayt): durum baytı 54. Alt yarı seviye 0-10, üst yarı şarj durumu.
        Dogru(DualSense.Pil(DsRapor(0x31, 78, 54, 0x07), 78, out p, out s) && p == 75 && !s, "bt %75");
        Dogru(DualSense.Pil(DsRapor(0x31, 78, 54, 0x15), 78, out p, out s) && p == 55 && s, "bt şarjda %55");
        Dogru(DualSense.Pil(DsRapor(0x31, 78, 54, 0x2A), 78, out p, out s) && p == 100 && s, "bt dolu, kablo takılı");
        Dogru(DualSense.Pil(DsRapor(0x31, 78, 54, 0x00), 78, out p, out s) && p == 5 && !s, "bt boşa yakın");
        // USB rapor 0x01 (64 bayt): durum baytı 53.
        Dogru(DualSense.Pil(DsRapor(0x01, 64, 53, 0x03), 64, out p, out s) && p == 35 && !s, "usb %35");
        // Bluetooth kısa rapor 0x01 (10 bayt): pil bilgisi yok.
        Dogru(!DualSense.Pil(DsRapor(0x01, 10, 5, 0x07), 10, out p, out s), "bt kısa rapor");
        Dogru(!DualSense.Pil(DsRapor(0x31, 78, 54, 0xB5), 78, out p, out s), "şarj hatası");
        Dogru(!DualSense.Pil(DsRapor(0x31, 78, 54, 0x0C), 78, out p, out s), "geçersiz seviye");
        Dogru(!DualSense.Pil(DsRapor(0x31, 40, 30, 0x07), 40, out p, out s), "kısa okuma");
        Dogru(Cihaz.Tanidik(0x054C, 0x0CE6) && Cihaz.Tanidik(0x054C, 0x0DF2), "dualsense tanıdık");
    }
}
