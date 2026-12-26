# Pavilion Fan

`PavilionFan.exe` dosyasını aç ve Windows’un yönetici izni istemini onayla. Uygulama bu bilgisayardaki HP Pavilion Gaming 15-ec2xxx, 434L1EA#AB8, 88DF anakart ve F.31 BIOS ile sınırlıdır. BIOS güncellenirse profil yeniden doğrulanana kadar fanlara erişim durur.

- Uygulama sistem tepsisinde başlar. **Ayarlar** bölümünde Windows oturumuyla birlikte başlatmayı ve açılışta tam hızı seçebilirsin. Varsayılan açılış modu **Salt okunur**.
- **Oyun modu** başlangıçta Squad ve CS2 için etkindir. **Ayarlar** bölümünde işlem adlarını virgülle ayırarak listeyi değiştirebilirsin. Uygulama her iki saniyede bir kontrol eder. Son seçili oyun kapandığında oyun modunun başlattığı tam hız sonlanır. Elle yaptığın seçim o oyun oturumu boyunca önceliklidir.
- **Hata kayıtları** son 120 olayı gösterir. Fan hızları ve hedefleri ham değerlerle kaydedilir. Kayıtlar ve ayarlar Windows kullanıcı profilinde saklanır.
- **Tam hız** her iki fanı da profilin üst sınırına ayarlar. Hızın yükselmesi birkaç saniye sürer. Küçültmek tam hızı açık tutar.
- **Yeniden okunuyor** görünürse denetleyicinin yanıtı gecikmiştir. Hız göstergeleri geçici olarak boş kalır. Uygulama, tam hız komutunu geri almadan okumayı tekrar dener. Bu sırada **Salt okunur** düğmesiyle tam hızı kapatabilirsin.
- Okuma zaman aşımı beş saniye boyunca sürerse uygulama tam hızdan çıkıp kontrolü BIOS’a vermeyi dener. Otomatik kontrole dönüş doğrulanırsa tam hız komutunu en az 2,5 saniye arayla, 30 saniyede en fazla üç kez yeniler. Tanınmayan hedefleri yeniden okur. Komut yazma hatasında hemen BIOS’a dönmeyi dener.
- Küçültme ve pencerenin kapatma düğmesi uygulamayı sistem tepsisine gönderir. Fan kontrolü arka planda devam eder. Tepsi simgesi Ryzen CPU sıcaklığını derece olarak gösterir ve iki saniyede bir yenilenir.
- Tepsi simgesine tıklayarak pencereyi açabilirsin. Ana pencerede de iki saniyede bir güncellenen CPU sıcaklığı gösterilir. Sağ tık menüsünde fan modları ve **Çıkış** bulunur.
- **Salt okunur** düğmesine dönmek veya tepsi menüsündeki **Çıkış** seçeneğini kullanmak, uygulamanın verdiği tam hız komutunu geri alır. Uygulama BIOS kontrolünü doğrular.
- Yüzdeler eski profildeki CPU ve GPU ölçeklerinden hesaplanır. Doğrudan devir/dakika ölçümü yoktur.

Uygulamayı görev yöneticisinden sonlandırırsan tam hız açık kalabilir. Uygulamayı yeniden aç. İki tam hız hedefini algılarsa **Kontrolü BIOS’a geri ver** düğmesi görünür. Okuma hatasında **Yeniden dene** seçeneğini kullan. BIOS’a dönüş doğrulanamıyorsa bilgisayarı yeniden başlat. Başka bir fan kontrol uygulamasıyla aynı anda kullanma.

## Kurulum ve eski uygulama

Bu bilgisayarda imzalı [PawnIO 2.2.0](https://github.com/namazso/PawnIO.Setup/releases/tag/2.2.0) kuruldu. Uygulama Program Files altındaki PawnIOLib.dll dosyasını ve gömülü, imzalı [LpcACPIEC modülünü](https://github.com/namazso/PawnIO.Modules/releases/tag/0.2.12) kullanır. Donanım erişimi HP’nin gömülü denetleyicisi üzerinden yapılır. Bu HP tarafından yayımlanmış bir program değildir. Kaynak ve LGPL 2.1 lisansı `third_party` dizinindedir.

CPU sıcaklığı aynı sürücüye ait imzalı AMDFamily17 modülü ile işlemcinin sıcaklık yazmacından okunur. Modülün kaynak kodu da `third_party` dizinindedir.

Fan adresleri Quarterblad tarafından hazırlanmış olan ve bu cihazda kullanılan `HP Pavilion Gaming Laptop 15-ec1xxxx_2xxxx.xml` dosyasından alındı. Çalışma sırasında bu dosyaya, NBFC’ye, OpenHardwareMonitorLib.dll dosyasına veya WinRing0’a ihtiyaç yoktur.

NBFC kaldırılmadı. Otomatik başlatılan tepsi kaydı kaldırıldı. NbfcService ve NBFC klasöründeki WinRing0 sürücüsünün başlatma türü elle başlatma olarak değiştirildi. Önceki ayarların kaydı `build/NBFC-startup-before.json` dosyasında. Eski sürücüyü tekrar yüklememek için NBFC’yi açma. Eski sürücünün bellekten çıkması için Windows’u yeniden başlat. [Microsoft’un WinRing0 uyarısı](https://support.microsoft.com/en-us/windows/security/threat-malware-protection/microsoft-defender-antivirus-alert-vulnerabledriver-winnt-winring0) bu sürücüde bilinen bir güvenlik açığı olduğunu doğruluyor.

## Derleme ve test

Kaynak kodu `src` klasöründedir. Uygulama kapalıyken bu klasörün üst dizininde PowerShell üzerinden `.\build.ps1` çalıştırılabilir. Windows’un .NET Framework x64 C# derleyicisiyle derler. Derleme testleri gerçek fanlara komut göndermez. Gerçek cihazdaki kısa testlerin sonuçları `build` dizininde `cycle-003206771.txt` ve `ui-003550898.txt` dosyalarına kaydedildi. İlk denemede zaman aşımı yaşandı. Sonraki denemelerde iki fanın hızlandığı ve her iki hedefin BIOS kontrolüne döndüğü doğrulandı.

Son testte tam hız 127 saniye boyunca açık kaldı. Gerçek fanlar çalışırken test katmanında iki kısa okuma gecikmesi oluşturuldu. Tam hız korundu ve kapanışta iki fanın hedefi de otomatiğe döndü. Test kaydı build/hold-004020959.txt içinde.
