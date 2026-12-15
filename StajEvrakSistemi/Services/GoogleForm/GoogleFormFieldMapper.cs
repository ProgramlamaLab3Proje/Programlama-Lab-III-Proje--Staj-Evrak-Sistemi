using System.Text;

namespace StajEvrakSistemi.Services.GoogleForm;

// Formdaki soruları başlıklarına bakarak GoogleFormSubmissionData alanlarıyla eşleştirir
// Her formun entry ID'leri farklı olduğu için eşleştirme ID'ye göre değil başlığa göre yapılır
public static class GoogleFormFieldMapper
{
    // Her alan için kabul edilen başlıklar (normalize edilmiş halleriyle)
    private static readonly Dictionary<SubmissionField, string[]> KnownTitles = new()
    {
        [SubmissionField.Department] = new[] { "bolumu", "bolum" },
        [SubmissionField.Term] = new[] { "egitimogretimdonemi", "egitimogretimyili", "ogretimyili", "donem" },
        [SubmissionField.FirstName] = new[] { "adi", "ad" },
        [SubmissionField.LastName] = new[] { "soyadi", "soyad" },
        [SubmissionField.NationalId] = new[] { "tckimlikno", "tcno", "tckimliknumarasi", "kimlikno" },
        [SubmissionField.Nationality] = new[] { "uyrugu", "uyruk" },
        [SubmissionField.BirthDate] = new[] { "dogumtarihi" },
        [SubmissionField.HealthAssistanceStatus] = new[] { "saglikyardimstatusu", "saglikstatusu" },
        [SubmissionField.InternshipStartDate] = new[] { "stajbaslangictarihi", "stajbaslamatarihi" },
        [SubmissionField.InternshipEndDate] = new[] { "stajbitistarihi" },
        [SubmissionField.InternshipDays] = new[] { "stajyaptigigunsayisi", "stajgunsayisi" },
        [SubmissionField.AbsentDays] = new[] { "devametmedigigunler", "devametmedigigunsayisi" },
        [SubmissionField.IsAbroad] = new[] { "yurtdisistajimi", "yurtdisistaji" },
        [SubmissionField.CompanyNameAndAddress] = new[] { "isletmeadiadresi", "isletmeadivaadresi" },
        [SubmissionField.StudentNumber] = new[] { "ogrencinumarasi", "ogrencino" },
        [SubmissionField.PhoneNumber] = new[] { "telefon", "telefonno", "telefonnumarasi", "iletisimnumarasi" },
        [SubmissionField.Email] = new[] { "eposta", "epostaadresi", "email", "mail" }
    };

    public static GoogleFormMapping Map(IEnumerable<GoogleFormField> questions)
    {
        var matched = new Dictionary<SubmissionField, GoogleFormField>();
        var unknown = new List<GoogleFormField>();

        foreach (GoogleFormField question in questions)
        {
            SubmissionField? field = FindField(Normalize(question.Title));

            // Tanınmayan ya da aynı alana ikinci kez denk gelen soru
            if (field == null || matched.ContainsKey(field.Value))
            {
                unknown.Add(question);
                continue;
            }

            matched[field.Value] = question;
        }

        var missing = Enum.GetValues<SubmissionField>()
            .Where(f => !matched.ContainsKey(f))
            .ToList();

        return new GoogleFormMapping(matched, missing, unknown);
    }

    private static SubmissionField? FindField(string normalizedTitle)
    {
        foreach (var (field, titles) in KnownTitles)
        {
            if (titles.Contains(normalizedTitle))
                return field;
        }
        return null;
    }

    // Eğitim Öğretim Dönemi -> egitimogretimdonemi, T.C. Kimlik No -> tckimlikno
    // Türkçe karakterler sadeleştirilir, harf ve rakam dışındaki her şey atılır
    public static string Normalize(string text)
    {
        var builder = new StringBuilder();
        foreach (char c in text)
        {
            char ch = c switch
            {
                'ı' or 'I' or 'İ' => 'i',
                'ğ' or 'Ğ' => 'g',
                'ü' or 'Ü' => 'u',
                'ş' or 'Ş' => 's',
                'ö' or 'Ö' => 'o',
                'ç' or 'Ç' => 'c',
                _ => char.ToLowerInvariant(c)
            };

            if (ch is >= 'a' and <= 'z' or >= '0' and <= '9')
                builder.Append(ch);
        }
        return builder.ToString();
    }
}