# Staj Evrak Doğrulama ve Yönetim Sistemi

Staj başvurularında kullanılan Ek-16 belgelerinin elle kontrol edilmesi zaman alan ve hataya açık bir süreçtir. Bu çalışmada, öğrencilerin Ek-16 belgelerini dijital ortama yükleyebildiği, belgedeki bilgilerin otomatik olarak okunup öğrencinin girdiği bilgilerle karşılaştırdığı ve başvuruların takip edilebildiği web tabanlı bir staj evrak doğrulama ve yönetim sistemi geliştirilmiştir.

## Kullanıcı Rolleri

Sistemde iki farklı kullanıcı rolü vardır. Öğrenci; kişisel ve staj bilgileri, Ek-16 belgesi ve Google Form bağlantısıyla başvuruda bulunup başvurularının durumlarını takip edebilir. Admin ise başvuru durumlarını yönetebilir, yüklenen belgelere bakabilir ve yalnızca tamamlanan başvurulardan Ek-17 üretebilir.

## Özellikler

- Kullanıcı şifreleri BCrypt ile hash'lenmekte, öğrenci ve yönetici rolleri için rol tabanlı yetkilendirme uygulanmaktadır.
- Yüklenen belgelerin formatı dosya uzantısı yanında dosya imzasıyla da doğrulanmaktadır.
- PDF ve DOCX belgelerinden doğrudan, fotoğraf ve taranmış belgelerden ise optik karakter tanıma (OCR) ile çıkarılan bilgiler normalize edilerek karşılaştırılmaktadır.
- Staj gün sayısı resmi tatiller düşülerek hesaplanmakta ve belgenin staj başlangıç tarihinden en az 30 gün önce teslim edilmesine dikkat edilmektedir.
- Başvuru durumları statü akışıyla yönetilmekte, statüsü tamamlandı olan başvuruların bilgileri Google Form'a otomatik olarak gönderilmekte ve Ek-17 belgesi oluşturulmaktadır.

## Kullanılan Teknolojiler

Sistem, .NET 10 üzerinde ASP.NET Core Razor Pages ile geliştirilmiş bir web uygulamasıdır. Veriler EF Core aracılığıyla SQLite veritabanında saklanır ve tablolar migration dosyalarıyla oluşturulur. Belge okuma işlemlerinde PDF metinleri PdfPig, DOCX metinleri DocumentFormat.OpenXml ile okunur; taranmış PDF'ler PDFtoImage ile görüntüye dönüştürülür ve bu görüntüler Azure AI Document Intelligence ile işlenir. Ek-17 belgesi ClosedXML ile oluşturulur, şifreler BCrypt.Net-Next ile hash'lenir. Google Form ile iletişim ise HttpClient ile sağlanır.

## Ekip

- Büşra Kibar (250229068)
- Buket Ünal (250229033)
- Elif Özkaradeniz (250229031)
