# Pil Göstergesi

Kablosuz mouse, klavye, kulaklık ve PS5 kumandasının şarj yüzdesini Windows görev çubuğunda gösteren küçük bir tepsi uygulaması.

## Desteklenen cihazlar

| Cihaz | Bağlantı | Nasıl okunuyor |
|---|---|---|
| Aula SC900PRO mouse (093A:522C / 622C) | 2.4G alıcı, kablo | Mouse'un kendiliğinden gönderdiği pil raporu |
| Compx 2.4G alıcılı klavyeler (3554:FA09, AULA F87/F99 Pro vb.) | 2.4G alıcı | Alıcıya pil sorgusu |
| PS5 DualSense / DualSense Edge | Bluetooth, USB | Kumandanın giriş raporundaki pil durumu |
| Bluetooth kulaklık, mouse, klavye | Bluetooth | Windows'un bildirdiği pil seviyesi |

## Tanınmayan cihaz raporu

Uygulama, USB ya da Bluetooth ile bağlı ama şarjını okuyamadığı bir mouse, klavye ya da kulaklık görürse bir kez "Tanınmayan cihaz" bildirimi gösterir ve cihazın teknik bilgilerini `rapor\` klasörüne yazar (HID arayüzleri, rapor yapıları, üreticiye özel kanallardan kısa ham veri örnekleri). Bu dosya, cihaz için yeni pil okuma kodu yazmaya yeter.

Rapor şunları **içermez**: tuş vuruşları (standart klavye/mouse kanalları okunmaz), seri numarası, Windows kullanıcı adı, tam Bluetooth adresi. Bilinmeyen cihazlara hiçbir komut gönderilmez.

Tepsi menüsü: **Şimdi yenile**, **Raporu aç**, **Rapor klasörünü göster**, **Windows ile başlat**, **Çıkış**.

## Derleme

.NET Framework 4 ile gelen `csc.exe` yeterli, başka bir şey gerekmez.

```
build.bat   :: PilGostergesi.exe'yi ve ikonlar\ altındaki sembolleri üretir
test.bat    :: birim testlerini derler ve çalıştırır
```

`PilGostergesi.exe /tara-hepsi` tepsi açmadan bağlı tüm USB/Bluetooth cihazlar için rapor yazar (geliştirme amaçlı).

## Dağıtım

Paylaşmak için yalnızca `PilGostergesi.exe` ve `ikonlar\` klasörü yeterli.
