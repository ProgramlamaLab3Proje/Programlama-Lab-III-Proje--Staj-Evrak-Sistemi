using PDFtoImage;
using SkiaSharp;
using UglyToad.PdfPig;
using System.Text.RegularExpressions;
using DocumentFormat.OpenXml.Packaging;
using W = DocumentFormat.OpenXml.Wordprocessing;
using A = DocumentFormat.OpenXml.Drawing;

namespace StajEvrakSistemi.Services;

// Görüntü kontrolünün sonucu
public class ImageCheckResult
{
    public bool Checked { get; set; }                 // kontrol yapılabildi mi (etiketler bulunabildi mi)
    public bool EmployerSignatureFound { get; set; }  // İmza / Kaşe alanında imza var mı
    public bool EmployerStampFound { get; set; }      // İmza / Kaşe alanında kaşe var mı
    public bool StudentApprovalSigned { get; set; }   // öğrenci onay kısmında imza var mı (olmamalı)
    public bool AdvisorApprovalSigned { get; set; }   // danışman onay kısmında imza var mı (olmamalı)
    public string? Note { get; set; }                 // kontrol yapılamadıysa nedeni
    public string? StudentApprovalText { get; set; }  // fotoğrafta öğrenci onay kutusuna elle yazılanlar
    public string? AdvisorApprovalText { get; set; }  // fotoğrafta danışman onay kutusuna elle yazılanlar
}

// PDF sayfasını resme çevirip imza, kaşe ve onay alanlarını piksel yoğunluğuna göre kontrol eder.
// Bölgeler sabit koordinatla değil, etiketlerin ("İmza / Kaşe", "Tarih:", "Adı:") konumuna göre bulunur,
// çünkü içerik uzadıkça tablolar kayıyor.
public static class DocumentImageInspector
{
    private const int Dpi = 150;

    // Eşik değerleri iki test belgesiyle belirlendi (yüzde olarak)
    private const double InkThreshold = 0.15;    // bu orandan fazla koyu piksel varsa imza var sayılır
    private const double StampThreshold = 0.8;   // bu orandan fazla renkli piksel varsa kaşe var sayılır

    // Sayfadaki bir kelime ya da bölge. Koordinatlar punto cinsinden, sayfanın sol üst köşesine göre.
    private record Box(string Text, double Left, double Top, double Right, double Bottom);

    public static ImageCheckResult InspectPdf(string filePath)
    {
        var result = new ImageCheckResult();
        byte[] pdfBytes = File.ReadAllBytes(filePath);

        // ----- 1) Kelimeleri ve konumlarını oku -----
        List<Box> words;
        double pageWidth, pageHeight;

        using (var document = PdfDocument.Open(pdfBytes))
        {
            var page = document.GetPage(1);
            pageWidth = page.Width;
            pageHeight = page.Height;

            // PdfPig'de y ekseni aşağıdan yukarı, resimde yukarıdan aşağı. Bu yüzden çeviriyoruz.
            words = page.GetWords()
                .Select(w => new Box(
                    w.Text,
                    w.BoundingBox.Left,
                    pageHeight - w.BoundingBox.Top,
                    w.BoundingBox.Right,
                    pageHeight - w.BoundingBox.Bottom))
                .ToList();
        }

        if (words.Count == 0)
        {
            result.Note = "Belgede metin bulunamadı (taranmış belge olabilir). Görüntü kontrolü OCR ile yapılacak.";
            return result;
        }

        // ----- 2) Etiketleri bul -----
        var stampLabel = words.FirstOrDefault(w => w.Text.StartsWith("Kaşe"));
        var signatureLabel = stampLabel == null ? null :
            words.FirstOrDefault(w => w.Text.StartsWith("İmza") && Math.Abs(w.Top - stampLabel.Top) < 3);
        var approvalHeader = stampLabel == null ? null :
            words.FirstOrDefault(w => w.Text.StartsWith("ÖĞRENCİNİN") && w.Top > stampLabel.Top);
        var studentDateLabel = approvalHeader == null ? null :
            words.FirstOrDefault(w => w.Text.StartsWith("Tarih:") && w.Top > approvalHeader.Top);
        var advisorNameLabel = approvalHeader == null ? null :
            words.FirstOrDefault(w => w.Text.StartsWith("Adı:") && w.Top > approvalHeader.Top);

        if (stampLabel == null || signatureLabel == null || approvalHeader == null || studentDateLabel == null || advisorNameLabel == null)
        {
            result.Note = "Belgede imza/onay alanlarının etiketleri bulunamadı, görüntü kontrolü yapılamadı.";
            return result;
        }

        // Onay tablosunun alt sınırı: altındaki "ÖNEMLİ NOT" yazısı (yoksa tahmini 30 punto)
        var importantNote = words.FirstOrDefault(w => w.Text.StartsWith("ÖNEMLİ") && w.Top > studentDateLabel.Top);
        double approvalBottom = importantNote?.Top ?? studentDateLabel.Bottom + 30;
        double rightEdge = pageWidth - 29; // tabloların sağ kenarı

        // ----- 3) Kontrol edilecek bölgeler -----
        var employerRegion = new Box("employer",
            signatureLabel.Left - 2, stampLabel.Bottom + 1, rightEdge, approvalHeader.Top - 2);

        var studentRegion = new Box("student",
            studentDateLabel.Left - 4, studentDateLabel.Top - 3, advisorNameLabel.Left - 6, approvalBottom - 3);

        var advisorRegion = new Box("advisor",
            advisorNameLabel.Left - 2, advisorNameLabel.Top - 3, rightEdge, approvalBottom - 3);

        // ----- 4) Sayfayı resme çevir ve bölgeleri incele -----
        using SKBitmap bitmap = Conversion.ToImage(pdfBytes, page: 0, options: new RenderOptions(Dpi: Dpi));
        double scale = bitmap.Width / pageWidth; // punto → piksel

        var employer = AnalyzeRegion(bitmap, employerRegion, words, scale);
        var student = AnalyzeRegion(bitmap, studentRegion, words, scale);
        var advisor = AnalyzeRegion(bitmap, advisorRegion, words, scale);

        result.EmployerSignatureFound = employer.InkPercent > InkThreshold;
        result.EmployerStampFound = employer.ColorPercent > StampThreshold;
        result.StudentApprovalSigned = student.InkPercent > InkThreshold || student.ColorPercent > InkThreshold;
        result.AdvisorApprovalSigned = advisor.InkPercent > InkThreshold || advisor.ColorPercent > InkThreshold;
        result.Checked = true;

        return result;
    }


    // Taranmış PDF'in ilk sayfasını JPEG olarak kaydeder (Azure OCR'a göndermek için).
    // PNG yerine JPEG: Azure'un ücretsiz planı 4 MB'tan büyük dosyaları kabul etmiyor, PNG bu sınırı aşabiliyor.
    public static void SavePdfPageAsJpeg(string pdfPath, string jpegPath)
    {
        byte[] pdfBytes = File.ReadAllBytes(pdfPath);

        using SKBitmap bitmap = Conversion.ToImage(pdfBytes, page: 0, options: new RenderOptions(Dpi: 200));
        using SKImage image = SKImage.FromBitmap(bitmap);
        using SKData data = image.Encode(SKEncodedImageFormat.Jpeg, 90);
        using FileStream stream = File.Create(jpegPath);

        data.SaveTo(stream);
    }


    private const int MaxOcrImageSide = 3000;                 // OCR için yeterli çözünürlük (piksel)
    private const long MaxOcrFileBytes = 4 * 1024 * 1024 - 100_000; // Azure ücretsiz plan sınırı: 4 MB (biraz pay bıraktık)

    // Fotoğrafı OCR'a hazırlar: doğru yöne çevirir, çok büyükse küçültür ve 4 MB'ı geçmeyen bir JPEG olarak kaydeder.
    // Telefonlar fotoğrafı bazen yan kaydedip "döndür" bilgisini ayrıca tutuyor (EXIF), onu da burada uyguluyoruz.
    public static void PrepareImageForOcr(string inputPath, string outputPath)
    {
        using var codec = SKCodec.Create(inputPath) ?? throw new InvalidOperationException("Resim açılamadı.");
        using var original = SKBitmap.Decode(codec) ?? throw new InvalidOperationException("Resim açılamadı.");

        // resmin düz görünmesi için kaç derece döndürülmesi gerektiği
        int degrees = codec.EncodedOrigin switch
        {
            SKEncodedOrigin.RightTop => 90,
            SKEncodedOrigin.BottomRight => 180,
            SKEncodedOrigin.LeftBottom => 270,
            _ => 0
        };

        bool swap = degrees == 90 || degrees == 270; // 90 ve 270 derecede en ile boy yer değiştirir
        int orientedWidth = swap ? original.Height : original.Width;
        int orientedHeight = swap ? original.Width : original.Height;

        float factor = Math.Min(1f, MaxOcrImageSide / (float)Math.Max(orientedWidth, orientedHeight));
        int outWidth = (int)(orientedWidth * factor);
        int outHeight = (int)(orientedHeight * factor);

        // döndürme ve küçültmeyi tek seferde yapıyoruz
        using var output = new SKBitmap(outWidth, outHeight);
        using (var canvas = new SKCanvas(output))
        {
            canvas.Clear(SKColors.White); // saydam PNG'lerde arka plan beyaz olsun
            canvas.Translate(outWidth / 2f, outHeight / 2f);
            canvas.RotateDegrees(degrees);
            canvas.Scale(factor);

            using var image = SKImage.FromBitmap(original);
            canvas.DrawImage(image, -original.Width / 2f, -original.Height / 2f,
                new SKSamplingOptions(SKFilterMode.Linear, SKMipmapMode.Linear));
        }

        // önce yüksek kalitede dene, 4 MB'ı geçerse kaliteyi düşür
        using var outImage = SKImage.FromBitmap(output);
        foreach (int quality in new[] { 90, 75, 60 })
        {
            using SKData data = outImage.Encode(SKEncodedImageFormat.Jpeg, quality);
            if (data.Size <= MaxOcrFileBytes || quality == 60)
            {
                using FileStream stream = File.Create(outputPath);
                data.SaveTo(stream);
                return;
            }
        }
    }

    // Bölgedeki koyu (imza) ve renkli (kaşe) piksellerin yüzdesini hesaplar.
    // Basılı kelimeler ve tablo çizgileri hesaba katılmaz.
    private static (double InkPercent, double ColorPercent) AnalyzeRegion(
        SKBitmap bitmap, Box region, List<Box> words, double scale)
    {
        int x0 = Math.Clamp((int)(region.Left * scale), 0, bitmap.Width);
        int x1 = Math.Clamp((int)(region.Right * scale), 0, bitmap.Width);
        int y0 = Math.Clamp((int)(region.Top * scale), 0, bitmap.Height);
        int y1 = Math.Clamp((int)(region.Bottom * scale), 0, bitmap.Height);

        int width = x1 - x0, height = y1 - y0;
        if (width <= 0 || height <= 0)
            return (0, 0);

        // Basılı kelimelerin üstünü "maske" ile kapat (etiketler, bilgisayarda yazılmış tarih vb.)
        var masked = new bool[height, width];
        foreach (var word in words)
        {
            if (word.Right < region.Left || word.Left > region.Right ||
                word.Bottom < region.Top || word.Top > region.Bottom)
                continue;

            int wx0 = Math.Max((int)((word.Left - region.Left) * scale) - 2, 0);
            int wx1 = Math.Min((int)((word.Right - region.Left) * scale) + 2, width);
            int wy0 = Math.Max((int)((word.Top - region.Top) * scale) - 2, 0);
            int wy1 = Math.Min((int)((word.Bottom - region.Top) * scale) + 2, height);

            for (int y = wy0; y < wy1; y++)
                for (int x = wx0; x < wx1; x++)
                    masked[y, x] = true;
        }

        var dark = new bool[height, width];
        var colored = new bool[height, width];

        for (int y = 0; y < height; y++)
        {
            for (int x = 0; x < width; x++)
            {
                if (masked[y, x])
                    continue;

                SKColor c = bitmap.GetPixel(x0 + x, y0 + y);
                dark[y, x] = IsDark(c);
                colored[y, x] = IsStampColor(c);
            }
        }

        // Tablo çizgileri: yarısından fazlası koyu olan satır ve sütunlar
        var lineRows = new bool[height];
        var lineCols = new bool[width];

        for (int y = 0; y < height; y++)
        {
            int count = 0;
            for (int x = 0; x < width; x++) if (dark[y, x]) count++;
            lineRows[y] = count > width / 2;
        }

        for (int x = 0; x < width; x++)
        {
            int count = 0;
            for (int y = 0; y < height; y++) if (dark[y, x]) count++;
            lineCols[x] = count > height / 2;
        }

        int ink = 0, color = 0;
        for (int y = 0; y < height; y++)
        {
            if (lineRows[y]) continue;
            for (int x = 0; x < width; x++)
            {
                if (lineCols[x]) continue;
                if (colored[y, x]) color++;
                else if (dark[y, x]) ink++;
            }
        }

        double total = width * height;
        return (ink * 100.0 / total, color * 100.0 / total);
    }


    // ================= ORTAK: PİKSEL SINIFLANDIRMA =================

    // Koyu piksel: imza (siyah ya da koyu lacivert kalem)
    private static bool IsDark(SKColor c)
    {
        return 0.299 * c.Red + 0.587 * c.Green + 0.114 * c.Blue < 150;
    }

    // Canlı renkte ve orta/açık tonda piksel: kaşe (mavi, mor, kırmızı).
    // Koyu lacivert imzalar buna girmez, IsDark tarafından imza sayılır.
    private static bool IsStampColor(SKColor c)
    {
        c.ToHsv(out _, out float saturation, out float value); // 0-100 arası
        return saturation > 31 && value > 50 && value < 92;
    }

    // ================= WORD (DOCX) =================
    // Word'de imza ve kaşe, tablonun ilgili hücresine eklenmiş resimler olarak duruyor.
    // Hücreyi etiketinden bulup içindeki resimlerin piksellerine bakıyoruz.

    private const double DocxInkThreshold = 0.5;    // % - bu orandan fazla koyu piksel varsa imza var
    private const double DocxStampThreshold = 2.0;  // % - bu orandan fazla renkli piksel varsa kaşe var

    public static ImageCheckResult InspectDocx(string filePath)
    {
        var result = new ImageCheckResult();

        using var document = WordprocessingDocument.Open(filePath, false);
        var mainPart = document.MainDocumentPart;
        var body = mainPart?.Document?.Body;

        if (mainPart == null || body == null)
        {
            result.Note = "Word belgesinin içeriği okunamadı.";
            return result;
        }

        // içinde başka tablo olmayan (en içteki) hücreler
        var cells = body.Descendants<W.TableCell>()
            .Where(cell => !cell.Descendants<W.Table>().Any())
            .ToList();

        var employerCell = FindCell(cells, @"İmza\s*/\s*Kaşe");
        var studentCell = FindCell(cells, @"arz\s*ederim");
        var advisorCell = FindCell(cells, @"Soyadı\s*:");

        if (employerCell == null || studentCell == null || advisorCell == null)
        {
            result.Note = "Word belgesinde imza/onay hücreleri bulunamadı, görüntü kontrolü yapılamadı.";
            return result;
        }

        var employer = AnalyzeCellImages(mainPart, employerCell);
        var student = AnalyzeCellImages(mainPart, studentCell);
        var advisor = AnalyzeCellImages(mainPart, advisorCell);

        result.EmployerSignatureFound = employer.InkPercent > DocxInkThreshold;
        result.EmployerStampFound = employer.ColorPercent > DocxStampThreshold;
        result.StudentApprovalSigned = student.InkPercent > DocxInkThreshold || student.ColorPercent > DocxInkThreshold;
        result.AdvisorApprovalSigned = advisor.InkPercent > DocxInkThreshold || advisor.ColorPercent > DocxInkThreshold;
        result.Checked = true;

        return result;
    }

    // Metni verilen kalıba uyan ilk hücreyi bulur
    private static W.TableCell? FindCell(List<W.TableCell> cells, string pattern)
    {
        return cells.FirstOrDefault(cell => Regex.IsMatch(cell.InnerText, pattern, RegexOptions.IgnoreCase));
    }

    // Hücredeki tüm resimlerin koyu (imza) ve renkli (kaşe) piksel yüzdesini hesaplar
    private static (double InkPercent, double ColorPercent) AnalyzeCellImages(
        MainDocumentPart mainPart, W.TableCell cell)
    {
        long total = 0, ink = 0, color = 0;

        foreach (var blip in cell.Descendants<A.Blip>())
        {
            // Blip: Word'deki resmin, dosyanın içindeki resim parçasına verdiği referans
            string? relationshipId = blip.Embed?.Value;
            if (relationshipId == null)
                continue;

            if (!mainPart.TryGetPartById(relationshipId, out var part) || part is not ImagePart imagePart)
                continue;

            // Resmi önce belleğe kopyalıyoruz: Word dosyasının içinden gelen akış (stream)
            // geri sarılamıyor, bu da bazı resimlerin okunamamasına yol açıyordu.
            byte[] imageBytes;
            using (var stream = imagePart.GetStream())
            using (var memory = new MemoryStream())
            {
                stream.CopyTo(memory);
                imageBytes = memory.ToArray();
            }

            using var bitmap = SKBitmap.Decode(imageBytes);
            if (bitmap == null)
                continue;

            for (int y = 0; y < bitmap.Height; y++)
            {
                for (int x = 0; x < bitmap.Width; x++)
                {
                    total++;
                    SKColor c = bitmap.GetPixel(x, y);

                    if (c.Alpha < 128)
                        continue; // saydam arka plan

                    if (IsStampColor(c)) color++;
                    else if (IsDark(c)) ink++;
                }
            }
        }

        if (total == 0)
            return (0, 0);

        return (ink * 100.0 / total, color * 100.0 / total);
    }


    // ================= FOTOĞRAF / TARANMIŞ BELGE (OCR) =================
    // Fotoğrafın içinde "şu yazı şurada" bilgisi yok, etiketlerin konumunu Azure OCR'dan alıyoruz.
    // Fotoğrafta ışık her yerde aynı değil (gölge, sarımsı kağıt), bu yüzden koyu pikseli sabit bir
    // eşikle değil, çevresindeki kağıdın parlaklığına göre buluyoruz.
    // Eşikler: el yazılı fotoğraf, geçerli/hatalı PNG ve imzası/kaşesi silinmiş kopyalarla belirlendi.

    private const double PhotoInkThreshold = 0.2;    // % - bu orandan fazla koyu piksel varsa imza var
    private const double PhotoStampThreshold = 0.5;  // % - bu orandan fazla renkli piksel varsa kaşe var
    private const int PaperBlockSize = 32;           // kağıt parlaklığının hesaplandığı karenin boyu (piksel)

    // Bölgelerin içinde kalan basılı etiketler: imza sayılmasınlar diye maskeleniyor
    private static readonly Regex PrintedLabel =
        new(@"^(İmza:?|/|Kaşe|Tarih:?|Adı:?|Soyadı:?)$", RegexOptions.IgnoreCase);

    public static ImageCheckResult InspectImage(string filePath, OcrResult ocr)
    {
        var result = new ImageCheckResult();

        using SKBitmap? bitmap = SKBitmap.Decode(filePath);
        if (bitmap == null || ocr.PageWidth <= 0 || ocr.Words.Count == 0)
        {
            result.Note = "Fotoğraf açılamadı veya üzerinde yazı okunamadı.";
            return result;
        }

        // Telefonlar bazı fotoğrafları yan kaydedip "döndür" bilgisini ayrıca tutuyor.
        // Resmin yönü OCR'ın gördüğü sayfayla uyuşmuyorsa konumlar kayar, kontrolü yapmıyoruz.
        if ((bitmap.Height >= bitmap.Width) != (ocr.PageHeight >= ocr.PageWidth))
        {
            result.Note = "Fotoğrafın yönü belirlenemedi.";
            return result;
        }

        double scale = bitmap.Width / (double)ocr.PageWidth; // OCR birimi → piksel

        var words = ocr.Words
            .Select(w => new Box(w.Text, w.Left, w.Top, w.Right, w.Bottom))
            .ToList();

        // ----- 1) Etiketleri bul -----
        var stampLabel = words.FirstOrDefault(w => w.Text.StartsWith("Kaşe"));
        if (stampLabel == null)
        {
            result.Note = "Fotoğrafta \"İmza / Kaşe\" etiketi bulunamadı.";
            return result;
        }

        double h = stampLabel.Bottom - stampLabel.Top; // bir satırın yüksekliği, boşlukları buna göre ayarlıyoruz

        var signatureLabel = words.FirstOrDefault(w => w.Text.StartsWith("İmza") && Math.Abs(w.Top - stampLabel.Top) < h);
        var titleLabel = words.FirstOrDefault(w => w.Text.StartsWith("Görev"));
        var approvalHeader = words.FirstOrDefault(w => w.Text.StartsWith("ÖĞRENCİNİN") && w.Top > stampLabel.Top);
        var sentenceEnd = approvalHeader == null ? null :
            words.FirstOrDefault(w => w.Text.StartsWith("ederim") && w.Top > approvalHeader.Top);
        var advisorNameLabel = approvalHeader == null ? null :
            words.FirstOrDefault(w => w.Text.StartsWith("Adı:") && w.Top > approvalHeader.Top);

        if (signatureLabel == null || approvalHeader == null || sentenceEnd == null || advisorNameLabel == null)
        {
            result.Note = "Fotoğrafta imza/onay alanlarının etiketleri bulunamadı.";
            return result;
        }

        // ----- 2) Kontrol edilecek bölgeler (OCR birimiyle) -----
        var importantNote = words.FirstOrDefault(w => w.Text.StartsWith("ÖNEMLİ") && w.Top > approvalHeader.Top);
        double bottom = importantNote != null ? importantNote.Top - h : advisorNameLabel.Bottom + 10 * h;
        double right = words.Max(w => w.Right);
        double top = titleLabel != null ? Math.Min(titleLabel.Top, stampLabel.Top) : stampLabel.Top;

        // öğrenci kutusunun sol kenarı: basılı onay cümlesinin satır başları
        var sentenceWords = words
            .Where(w => w.Top >= approvalHeader.Bottom && w.Bottom <= sentenceEnd.Bottom && w.Right < advisorNameLabel.Left)
            .ToList();
        double studentLeft = sentenceWords.Count > 0 ? sentenceWords.Min(w => w.Left) : 0;

        var employerRegion = new Box("employer",
            signatureLabel.Left - 0.3 * h, top - 0.5 * h, right, approvalHeader.Top - 0.3 * h);

        var studentRegion = new Box("student",
            studentLeft, sentenceEnd.Bottom + 0.3 * h, advisorNameLabel.Left - 0.5 * h, bottom);

        var advisorRegion = new Box("advisor",
            advisorNameLabel.Left - 0.3 * h, advisorNameLabel.Top - 0.3 * h, right, bottom);

        // ----- 3) Bölgeleri incele -----
        var employer = AnalyzePhotoRegion(bitmap, employerRegion, words, scale);
        var student = AnalyzePhotoRegion(bitmap, studentRegion, words, scale);
        var advisor = AnalyzePhotoRegion(bitmap, advisorRegion, words, scale);

        result.EmployerSignatureFound = employer.InkPercent > PhotoInkThreshold;
        // Kaşenin içinde yazı olur (firma adı, şehir), imzada okunabilir kelime olmaz.
        // Böylece siyah-beyaz çıktıdaki ya da siyah mürekkepli kaşeyi de renge bakmadan tanıyabiliyoruz.
        result.EmployerStampFound = employer.ColorPercent > PhotoStampThreshold
                                    || CountStampWords(words, employerRegion) >= 2;
        result.StudentApprovalSigned = student.InkPercent > PhotoInkThreshold || student.ColorPercent > PhotoInkThreshold;
        result.AdvisorApprovalSigned = advisor.InkPercent > PhotoInkThreshold || advisor.ColorPercent > PhotoInkThreshold;

        // onay kutularına elle yazılanlar: OCR'ın metin sırasına değil, kelimenin konumuna göre
        result.StudentApprovalText = HandwrittenText(words, studentRegion);
        result.AdvisorApprovalText = HandwrittenText(words, advisorRegion);

        result.Checked = true;
        return result;
    }

    // Bölgedeki koyu (imza) ve renkli (kaşe) piksellerin yüzdesi. Gölgeye ve hafif eğik çekime dayanıklı.
    private static (double InkPercent, double ColorPercent) AnalyzePhotoRegion(
        SKBitmap bitmap, Box region, List<Box> words, double scale)
    {
        int x0 = Math.Clamp((int)(region.Left * scale), 0, bitmap.Width);
        int x1 = Math.Clamp((int)(region.Right * scale), 0, bitmap.Width);
        int y0 = Math.Clamp((int)(region.Top * scale), 0, bitmap.Height);
        int y1 = Math.Clamp((int)(region.Bottom * scale), 0, bitmap.Height);

        int width = x1 - x0, height = y1 - y0;
        if (width <= 0 || height <= 0)
            return (0, 0);

        // 1) her pikselin parlaklığı ve kaşe rengi olup olmadığı
        var gray = new double[height, width];
        var colored = new bool[height, width];

        for (int y = 0; y < height; y++)
        {
            for (int x = 0; x < width; x++)
            {
                SKColor c = bitmap.GetPixel(x0 + x, y0 + y);
                gray[y, x] = 0.299 * c.Red + 0.587 * c.Green + 0.114 * c.Blue;
                colored[y, x] = IsStampColor(c);
            }
        }

        // 2) koyu piksel: bulunduğu karedeki kağıttan belirgin şekilde koyu olan (gölgeye dayanıklı)
        var dark = new bool[height, width];

        for (int by = 0; by < height; by += PaperBlockSize)
        {
            for (int bx = 0; bx < width; bx += PaperBlockSize)
            {
                int ey = Math.Min(by + PaperBlockSize, height);
                int ex = Math.Min(bx + PaperBlockSize, width);

                var values = new List<double>();
                for (int y = by; y < ey; y++)
                    for (int x = bx; x < ex; x++)
                        values.Add(gray[y, x]);

                values.Sort();
                double paper = values[(int)(values.Count * 0.9)]; // karenin en parlak %10'u kağıt kabul ediliyor

                for (int y = by; y < ey; y++)
                    for (int x = bx; x < ex; x++)
                        dark[y, x] = gray[y, x] < paper * 0.6;
            }
        }

        // 3) basılı etiketleri ("Tarih:", "İmza:" ...) maskele
        foreach (var word in words)
        {
            if (!PrintedLabel.IsMatch(word.Text) ||
                word.Right < region.Left || word.Left > region.Right ||
                word.Bottom < region.Top || word.Top > region.Bottom)
                continue;

            int wx0 = Math.Max((int)((word.Left - region.Left) * scale) - 3, 0);
            int wx1 = Math.Min((int)((word.Right - region.Left) * scale) + 3, width);
            int wy0 = Math.Max((int)((word.Top - region.Top) * scale) - 3, 0);
            int wy1 = Math.Min((int)((word.Bottom - region.Top) * scale) + 3, height);

            for (int y = wy0; y < wy1; y++)
            {
                for (int x = wx0; x < wx1; x++)
                {
                    dark[y, x] = false;
                    colored[y, x] = false;
                }
            }
        }

        // 4) tablo çizgileri: uzun, kesintisiz koyu şeritler.
        //    Fotoğraf biraz eğik olabildiği için satırın tamamına değil, şeridin uzunluğuna bakıyoruz.
        var line = new bool[height, width];
        int minHorizontal = (int)(width * 0.15);
        int minVertical = (int)(height * 0.3);

        for (int y = 0; y < height; y++)
        {
            int x = 0;
            while (x < width)
            {
                if (!dark[y, x]) { x++; continue; }

                int end = x;
                while (end < width && dark[y, end]) end++;

                if (end - x >= minHorizontal)
                    for (int i = x; i < end; i++) line[y, i] = true;

                x = end;
            }
        }

        for (int x = 0; x < width; x++)
        {
            int y = 0;
            while (y < height)
            {
                if (!dark[y, x]) { y++; continue; }

                int end = y;
                while (end < height && dark[end, x]) end++;

                if (end - y >= minVertical)
                    for (int i = y; i < end; i++) line[i, x] = true;

                y = end;
            }
        }

        line = Grow(line, 2); // fotoğrafta çizgi kenarları bulanık, çevresini de çizgi sayıyoruz

        // 5) kaşe pikselleri ve kaşenin hemen çevresi (kaşenin koyu kenarları imza sayılmasın)
        var stamp = new bool[height, width];
        for (int y = 0; y < height; y++)
            for (int x = 0; x < width; x++)
                stamp[y, x] = colored[y, x] && !line[y, x];

        var nearStamp = Grow(stamp, 4);

        // 6) say
        int ink = 0, color = 0;
        for (int y = 0; y < height; y++)
        {
            for (int x = 0; x < width; x++)
            {
                if (stamp[y, x])
                    color++;
                else if (dark[y, x] && !colored[y, x] && !line[y, x] && !nearStamp[y, x])
                    ink++;
            }
        }

        double total = width * height;
        return (ink * 100.0 / total, color * 100.0 / total);
    }

    // İşaretli piksellerin "r" piksel çevresini de işaretler
    private static bool[,] Grow(bool[,] mask, int r)
    {
        int height = mask.GetLength(0), width = mask.GetLength(1);
        var result = new bool[height, width];

        for (int y = 0; y < height; y++)
        {
            for (int x = 0; x < width; x++)
            {
                if (!mask[y, x]) continue;

                for (int yy = Math.Max(y - r, 0); yy <= Math.Min(y + r, height - 1); yy++)
                    for (int xx = Math.Max(x - r, 0); xx <= Math.Min(x + r, width - 1); xx++)
                        result[yy, xx] = true;
            }
        }

        return result;
    }

    // Bölgenin içinde kalan, basılı etiket olmayan kelimeleri birleştirir. Bir şey yoksa null.
    private static string? HandwrittenText(List<Box> words, Box region)
    {
        var texts = words
            .Where(w => !PrintedLabel.IsMatch(w.Text))
            .Where(w =>
            {
                double centerX = (w.Left + w.Right) / 2, centerY = (w.Top + w.Bottom) / 2;
                return centerX >= region.Left && centerX <= region.Right &&
                       centerY >= region.Top && centerY <= region.Bottom;
            })
            .Select(w => w.Text)
            .ToList();

        return texts.Count > 0 ? string.Join(" ", texts) : null;
    }


    // Bölgede kaşe yazısı olabilecek kelimeleri sayar: basılı etiket olmayan ve en az 3 harf içeren kelimeler.
    // (Azure imzayı bazen "MA" gibi kısa bir kelime sanıyor, kısa olanları bu yüzden saymıyoruz.)
    private static int CountStampWords(List<Box> words, Box region)
    {
        return words.Count(w =>
        {
            double centerX = (w.Left + w.Right) / 2, centerY = (w.Top + w.Bottom) / 2;
            bool inside = centerX >= region.Left && centerX <= region.Right &&
                          centerY >= region.Top && centerY <= region.Bottom;

            return inside
                && !PrintedLabel.IsMatch(w.Text)
                && w.Text.Count(char.IsLetter) >= 3;
        });
    }
}