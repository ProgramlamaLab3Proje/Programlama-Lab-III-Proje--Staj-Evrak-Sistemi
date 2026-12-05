using System.Text.RegularExpressions;

namespace StajEvrakSistemi.Services.GoogleForm;

// URL'nin Google Form adresi biçiminde olup olmadığını internete çıkmadan kontrol eder
// Erişilebilirlik kontrolü GoogleFormService içinde yapılır
public static class GoogleFormUrlValidator
{
    // https://docs.google.com/forms/d/e/<yayın kimliği>/viewform  -> öğrencilerle paylaşılan bağlantı
    private static readonly Regex PublishedFormPath =
        new(@"^/forms/d/e/[A-Za-z0-9_-]{20,}(/(viewform|formResponse))?/?$", RegexOptions.IgnoreCase);

    // https://docs.google.com/forms/d/<form kimliği>/viewform  -> bu da açılabilir
    private static readonly Regex FormIdViewPath =
        new(@"^/forms/d/[A-Za-z0-9_-]{20,}(/viewform)?/?$", RegexOptions.IgnoreCase);

    // https://docs.google.com/forms/d/<form kimliği>/edit  -> yalnızca form sahibi açabilir
    private static readonly Regex FormEditPath =
        new(@"^/forms/d/[A-Za-z0-9_-]{20,}/edit", RegexOptions.IgnoreCase);

    // https://forms.gle/<kısa kod>
    private static readonly Regex ShortLinkPath =
        new(@"^/[A-Za-z0-9]{5,}/?$");

    // Biçim uygunsa null, değilse kullanıcıya gösterilecek hata mesajını döndürür
    public static string? CheckFormat(string? input)
    {
        if (string.IsNullOrWhiteSpace(input))
            return "Lütfen Google Form bağlantısını giriniz.";

        if (!Uri.TryCreate(input.Trim(), UriKind.Absolute, out Uri? uri))
            return "Girilen metin geçerli bir bağlantı değil.";

        if (uri.Scheme != Uri.UriSchemeHttps && uri.Scheme != Uri.UriSchemeHttp)
            return "Bağlantı http veya https ile başlamalıdır.";

        string host = uri.Host.ToLowerInvariant();
        string path = uri.AbsolutePath;

        if (host == "forms.gle")
        {
            return ShortLinkPath.IsMatch(path)
                ? null
                : "forms.gle bağlantısı eksik veya hatalı görünüyor.";
        }

        if (host != "docs.google.com")
            return "Bağlantı bir Google Form adresi değil (docs.google.com/forms veya forms.gle olmalı).";

        if (FormEditPath.IsMatch(path))
            return "Bu formun düzenleme bağlantısı. Lütfen formdaki \"Gönder\" düğmesinden alınan paylaşım bağlantısını giriniz.";

        if (PublishedFormPath.IsMatch(path) || FormIdViewPath.IsMatch(path))
            return null;

        return "Bağlantı bir Google Form adresi değil (docs.google.com/forms/... biçiminde olmalı).";
    }
}
