using Azure;
using Azure.AI.DocumentIntelligence;

namespace StajEvrakSistemi.Services;

// OCR ile okunan tek bir kelime.
// Koordinatlar sayfanın sol üst köşesine göre, OcrResult.Unit biriminde.
public class OcrWord
{
    public string Text { get; set; } = "";
    public double Left { get; set; }
    public double Top { get; set; }
    public double Right { get; set; }
    public double Bottom { get; set; }
    public double Confidence { get; set; } // 0-1 arası: servis bu okumadan ne kadar emin
}

// Formdaki işaretlenebilir kutucuk (☐ / ☒)
public class OcrSelectionMark
{
    public bool IsSelected { get; set; }
    public double Left { get; set; }
    public double Top { get; set; }
    public double Right { get; set; }
    public double Bottom { get; set; }
    public double Confidence { get; set; }
}

// OCR sonucunun tamamı
public class OcrResult
{
    public string Content { get; set; } = "";      // sayfadaki tüm metin, okuma sırasıyla
    public double PageWidth { get; set; }
    public double PageHeight { get; set; }
    public string Unit { get; set; } = "";         // resimlerde "pixel", PDF'lerde "inch"
    public List<OcrWord> Words { get; set; } = new();
    public List<OcrSelectionMark> SelectionMarks { get; set; } = new();
}

// OCR servisinin sözleşmesi. Azure yerine başka bir servis kullanılırsa
// sadece bu arayüzü uygulayan yeni bir sınıf yazmak yeterli.
public interface IOcrService
{
    bool IsConfigured { get; }                 // endpoint ve anahtar tanımlı mı
    Task<OcrResult> ReadAsync(string filePath);
}

// Azure Document Intelligence ile OCR
public class AzureOcrService : IOcrService
{
    private readonly DocumentIntelligenceClient? _client;

    public AzureOcrService(IConfiguration configuration)
    {
        // Değerler User Secrets'tan geliyor, kodda ya da Git'te durmuyor
        string? endpoint = configuration["AzureDocumentIntelligence:Endpoint"];
        string? key = configuration["AzureDocumentIntelligence:Key"];

        // Anahtarı olmayan bir takım arkadaşında uygulama çökmesin diye burada hata vermiyoruz
        if (!string.IsNullOrWhiteSpace(endpoint) && !string.IsNullOrWhiteSpace(key))
            _client = new DocumentIntelligenceClient(new Uri(endpoint), new AzureKeyCredential(key));
    }

    public bool IsConfigured => _client != null;

    public async Task<OcrResult> ReadAsync(string filePath)
    {
        if (_client == null)
            throw new InvalidOperationException("Azure Document Intelligence ayarları (endpoint/anahtar) bulunamadı.");

        byte[] bytes = await File.ReadAllBytesAsync(filePath);

        // "prebuilt-layout" modeli: basılı ve el yazısı metin, kelime konumları ve işaretli kutucuklar
        Operation<AnalyzeResult> operation = await _client.AnalyzeDocumentAsync(
            WaitUntil.Completed, "prebuilt-layout", BinaryData.FromBytes(bytes));

        AnalyzeResult analysis = operation.Value;
        var result = new OcrResult { Content = analysis.Content ?? "" };

        if (analysis.Pages.Count == 0)
            return result;

        var page = analysis.Pages[0]; // Ek-16 tek sayfa
        result.PageWidth = page.Width ?? 0;
        result.PageHeight = page.Height ?? 0;
        result.Unit = page.Unit?.ToString() ?? "";

        foreach (var word in page.Words)
        {
            var box = ToBox(word.Polygon);
            result.Words.Add(new OcrWord
            {
                Text = word.Content,
                Left = box.Left, Top = box.Top, Right = box.Right, Bottom = box.Bottom,
                Confidence = word.Confidence
            });
        }

        foreach (var mark in page.SelectionMarks)
        {
            var box = ToBox(mark.Polygon);
            result.SelectionMarks.Add(new OcrSelectionMark
            {
                IsSelected = mark.State == DocumentSelectionMarkState.Selected,
                Left = box.Left, Top = box.Top, Right = box.Right, Bottom = box.Bottom,
                Confidence = mark.Confidence
            });
        }

        return result;
    }

    // Azure konumu 4 köşe noktası olarak veriyor (x1,y1,x2,y2,x3,y3,x4,y4).
    // Biz bunu dikdörtgene (sol, üst, sağ, alt) çeviriyoruz.
    private static (double Left, double Top, double Right, double Bottom) ToBox(IReadOnlyList<float> polygon)
    {
        if (polygon == null || polygon.Count < 8)
            return (0, 0, 0, 0);

        var xs = new[] { polygon[0], polygon[2], polygon[4], polygon[6] };
        var ys = new[] { polygon[1], polygon[3], polygon[5], polygon[7] };
        return (xs.Min(), ys.Min(), xs.Max(), ys.Max());
    }
}