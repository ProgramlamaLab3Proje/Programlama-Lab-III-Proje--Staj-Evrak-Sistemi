namespace StajEvrakSistemi.Services.GoogleForm;

// Google Form'daki tek bir sorunun bilgilerini tutar
// Form gönderilirken her cevap "entry.<EntryId>" adıyla POST edilir
public class GoogleFormField
{
    public string EntryId { get; }
    public string Title { get; }          // sorunun formda görünen başlığı
    public GoogleFormQuestionType Type { get; }
    public bool IsRequired { get; }

    public GoogleFormField(string entryId, string title, GoogleFormQuestionType type, bool isRequired)
    {
        EntryId = entryId;
        Title = title;
        Type = type;
        IsRequired = isRequired;
    }

    // Tarih sorularında Google cevabı tek alan olarak değil,
    // entry.X_year / entry.X_month / entry.X_day şeklinde üç parça bekler
    public bool NeedsSplitDate => Type == GoogleFormQuestionType.Date;
}

// Google'ın FB_PUBLIC_LOAD_DATA_ içinde kullandığı soru tipi numaraları
public enum GoogleFormQuestionType
{
    ShortAnswer = 0,
    Paragraph = 1,
    MultipleChoice = 2,
    Dropdown = 3,
    Checkboxes = 4,
    LinearScale = 5,
    Title = 6,
    Grid = 7,
    PageBreak = 8,
    Date = 9,
    Time = 10,
    Unknown = -1
}

// Soru tipini kullanıcıya Türkçe göstermek için
public static class GoogleFormQuestionTypeExtensions
{
    public static string ToTurkish(this GoogleFormQuestionType type)
    {
        return type switch
        {
            GoogleFormQuestionType.ShortAnswer => "Kısa yanıt",
            GoogleFormQuestionType.Paragraph => "Paragraf",
            GoogleFormQuestionType.MultipleChoice => "Çoktan seçmeli",
            GoogleFormQuestionType.Dropdown => "Açılır liste",
            GoogleFormQuestionType.Checkboxes => "Onay kutuları",
            GoogleFormQuestionType.LinearScale => "Doğrusal ölçek",
            GoogleFormQuestionType.Title => "Başlık",
            GoogleFormQuestionType.Grid => "Tablo",
            GoogleFormQuestionType.PageBreak => "Bölüm ayırıcı",
            GoogleFormQuestionType.Date => "Tarih",
            GoogleFormQuestionType.Time => "Saat",
            _ => "Bilinmiyor"
        };
    }
}
