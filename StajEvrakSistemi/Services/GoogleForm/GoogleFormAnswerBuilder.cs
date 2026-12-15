using System.Globalization;

namespace StajEvrakSistemi.Services.GoogleForm;

// GoogleFormSubmissionData'daki değerleri Google Form'un beklediği "entry.X = değer" çiftlerine çevirir
// gönderim GoogleFormService içinde yapılır.
public static class GoogleFormAnswerBuilder
{
    public static List<KeyValuePair<string, string>> Build(GoogleFormMapping mapping, GoogleFormSubmissionData data)
    {
        var answers = new List<KeyValuePair<string, string>>();

        foreach (var (field, question) in mapping.Matched)
        {
            object? value = GetValue(field, data);
            AddAnswer(answers, question, value);
        }

        return answers;
    }

    // alanın değerini veri sınıfından alır; değer yoksa null döner
    private static object? GetValue(SubmissionField field, GoogleFormSubmissionData data) => field switch
    {
        SubmissionField.Department => data.Department,
        SubmissionField.Term => data.Term,
        SubmissionField.FirstName => data.FirstName,
        SubmissionField.LastName => data.LastName,
        SubmissionField.NationalId => data.NationalId,
        SubmissionField.Nationality => data.Nationality,
        SubmissionField.BirthDate => data.BirthDate,
        SubmissionField.HealthAssistanceStatus =>
            data.HealthAssistanceStatus is >= 1 and <= 6 ? data.HealthAssistanceStatus : null,
        SubmissionField.InternshipStartDate => data.InternshipStartDate,
        SubmissionField.InternshipEndDate => data.InternshipEndDate,
        SubmissionField.InternshipDays => data.InternshipDays > 0 ? data.InternshipDays : null,
        SubmissionField.AbsentDays => data.AbsentDays,
        SubmissionField.IsAbroad => data.IsAbroad ? "E" : "H",   // Ek-16 ve Ek-17'deki seçenekler
        SubmissionField.CompanyNameAndAddress => data.CompanyNameAndAddress,
        SubmissionField.StudentNumber => data.StudentNumber,
        SubmissionField.PhoneNumber => data.PhoneNumber,
        SubmissionField.Email => data.Email,
        _ => null
    };

    private static void AddAnswer(List<KeyValuePair<string, string>> answers, GoogleFormField question, object? value)
    {
        switch (value)
        {
            // boş değerler gönderilmez
            case null:
                return;
            case string text when string.IsNullOrWhiteSpace(text):
                return;
            case DateTime date when date == default:
                return;

            // tarih sorularında Google yıl, ay ve günü ayrı alanlar olarak bekler
            case DateTime date when question.NeedsSplitDate:
                answers.Add(new(question.EntryId + "_year", date.Year.ToString(CultureInfo.InvariantCulture)));
                answers.Add(new(question.EntryId + "_month", date.Month.ToString(CultureInfo.InvariantCulture)));
                answers.Add(new(question.EntryId + "_day", date.Day.ToString(CultureInfo.InvariantCulture)));
                return;

            // tarih, kısa yanıt sorusuna yazılacaksa metin olarak gönderilir
            case DateTime date:
                answers.Add(new(question.EntryId, date.ToString("dd.MM.yyyy", CultureInfo.InvariantCulture)));
                return;

            case int number:
                answers.Add(new(question.EntryId, number.ToString(CultureInfo.InvariantCulture)));
                return;

            default:
                answers.Add(new(question.EntryId, value.ToString()!.Trim()));
                return;
        }
    }
}