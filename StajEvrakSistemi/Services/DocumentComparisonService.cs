
using System.Globalization; // tarihleri Türkçe kültür ayarlarına göre yorumlamak için
using System.Text.RegularExpressions; // metinleri regex ile düzenlemek ve rakam dışındaki karakterleri temizlemek için kullanılıyor
using StajEvrakSistemi.Models;

namespace StajEvrakSistemi.Services;

public class DocumentFieldComparison
{
    public string FieldName { get; set; } = "";
    public string DocumentValue { get; set; } = "";
    public string EnteredValue { get; set; } = "";
    public bool IsMatch { get; set; }
}

public static class DocumentComparisonService
{
    // StudentInformationsın hem öğrencinin girdiği başvuru hem de test veri setinden alınmasını sağlar (ben csv için ekledim -büşra)
    public static List<DocumentFieldComparison> Compare(
        ExtractedStudentFields extracted,
        StudentInformations entered)
    {
        return new List<DocumentFieldComparison>
        {
            CompareText(
                "T.C. Kimlik No",
                extracted.TcKimlikNo,
                entered.NationalId,
                NormalizeDigits),

            CompareText(
                "Öğrenci Numarası",
                extracted.StudentNumber,
                entered.StudentNumber,
                NormalizeDigits),

            CompareDate(
                extracted.BirthDate,
                entered.BirthDate),

            CompareText(
                "Telefon",
                extracted.Phone,
                entered.PhoneNumber,
                NormalizePhone),

            CompareText(
                "Adres",
                extracted.Address,
                entered.Address,
                NormalizeAddress)
        };
    }

    private static DocumentFieldComparison CompareText(
        string fieldName,
        string? documentValue,
        string? enteredValue,
        Func<string, string> normalize) // string alan ve string döndüren bir metot al
    {
        string document = documentValue?.Trim() ?? "";
        string form = enteredValue?.Trim() ?? "";

        return new DocumentFieldComparison
        {
            FieldName = fieldName,
            DocumentValue = document,
            EnteredValue = form,
            IsMatch = document.Length > 0 &&
                      form.Length > 0 &&
                      normalize(document) == normalize(form)
        };
    }

    private static DocumentFieldComparison CompareDate(
        string? documentValue,
        DateTime enteredValue)
    {
        bool documentDateValid = DateTime.TryParse(
            documentValue,
            CultureInfo.GetCultureInfo("tr-TR"), // Türkçe tarih kültürünü kullanır
            DateTimeStyles.None,
            out DateTime documentDate);

        bool enteredDateValid = enteredValue != DateTime.MinValue;

        return new DocumentFieldComparison
        {
            FieldName = "Doğum Tarihi",
            DocumentValue = documentValue ?? "",
            EnteredValue = enteredDateValid
                ? enteredValue.ToString("dd.MM.yyyy")
                : "",
            IsMatch = documentDateValid &&
                      enteredDateValid &&
                      documentDate.Date == enteredValue.Date
        };
    }

    private static string NormalizeDigits(string value)
    {
        return Regex.Replace(value, @"\D", "");
    }

    private static string NormalizePhone(string value)
    {
        string digits = NormalizeDigits(value);

        if (digits.StartsWith("90") && digits.Length == 12)
            digits = digits[2..];

        if (digits.StartsWith("0") && digits.Length == 11)
            digits = digits[1..];

        return digits;
    }

    private static string NormalizeAddress(string value)
    {
        // Türkçe kurallarına göre küçük harfe çeviriyoruz (İ → i, I → ı).
        string lower = value.ToLower(CultureInfo.GetCultureInfo("tr-TR"));

        // Türkçe harfleri sadeleştiriyoruz. Böylece hem "KOCAELI" gibi noktasız I ile yazılanlar,
        // hem de el yazısında OCR'ın noktasını/çengelini kaçırdığı harfler ("Yesilova") eşleşir.
        lower = lower
            .Replace('ı', 'i')
            .Replace('ş', 's')
            .Replace('ğ', 'g')
            .Replace('ü', 'u')
            .Replace('ö', 'o')
            .Replace('ç', 'c');

        // Formda mahalle ve cadde ayrı kutularda girildiği için kullanıcı "Mah.", "Cad." yazmayabilir.
        // Karşılaştırmada bu ekleri yok sayıyoruz ("Atakent Mah." ile "Atakent" eşleşsin).
        // (harfler yukarıda sadeleştirildiği için "sokağı" burada "sokagi" olarak yazılı)
        lower = Regex.Replace(
            lower,
            @"\b(mahallesi|mahalle|mah|caddesi|cadde|cad|sokagi|sokak|sok|bulvari|bulvar|blv|no|daire)\b",
            "");

        return Regex.Replace(lower, @"[^\p{L}\p{N}]", "");
    }
}
