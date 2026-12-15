namespace StajEvrakSistemi.Services.GoogleForm;

// GoogleFormSubmissionData'daki her alanın kimliği
public enum SubmissionField
{
    Department,
    Term,
    FirstName,
    LastName,
    NationalId,
    Nationality,
    BirthDate,
    HealthAssistanceStatus,
    InternshipStartDate,
    InternshipEndDate,
    InternshipDays,
    AbsentDays,
    IsAbroad,
    CompanyNameAndAddress,
    StudentNumber,
    PhoneNumber,
    Email
}

// Form soruları ile bizim alanlarımızın eşleştirme sonucunu tutar
public class GoogleFormMapping
{
    // Eşleşen alanlar: hangi alan formdaki hangi soruya yazılacak
    public IReadOnlyDictionary<SubmissionField, GoogleFormField> Matched { get; }

    // Elimizde olup formda karşılığı bulunamayan alanlar (bilgi amaçlı)
    public IReadOnlyList<SubmissionField> MissingInForm { get; }

    // Formda olup tanınamayan sorular
    public IReadOnlyList<GoogleFormField> UnknownQuestions { get; }

    // Tanınmayan zorunlu bir soru varsa Google cevabı kabul etmez, gönderim yapılamaz
    public bool CanSubmit => !UnknownQuestions.Any(q => q.IsRequired);

    public GoogleFormMapping(
        Dictionary<SubmissionField, GoogleFormField> matched,
        List<SubmissionField> missingInForm,
        List<GoogleFormField> unknownQuestions)
    {
        Matched = matched;
        MissingInForm = missingInForm;
        UnknownQuestions = unknownQuestions;
    }
}