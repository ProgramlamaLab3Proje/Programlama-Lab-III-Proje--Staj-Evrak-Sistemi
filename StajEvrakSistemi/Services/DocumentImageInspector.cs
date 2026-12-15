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
}