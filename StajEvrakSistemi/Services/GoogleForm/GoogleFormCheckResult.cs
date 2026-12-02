namespace StajEvrakSistemi.Services.GoogleForm;

// Form URL kontrolünün sonucunu tutar
// Nesne yalnızca Success/Failure fabrika metotlarıyla oluşturulur
public class GoogleFormCheckResult
{
    public bool IsValid { get; private set; }
    public string ErrorMessage { get; private set; } = "";

    public string FormTitle { get; private set; } = "";

    // Öğrencinin açtığı adres (viewform)
    public string ViewUrl { get; private set; } = "";

    // Cevapların POST edileceği adres (formResponse)
    public string ResponseUrl { get; private set; } = "";

    public IReadOnlyList<GoogleFormField> Fields { get; private set; } = new List<GoogleFormField>();

    private GoogleFormCheckResult() { }

    public static GoogleFormCheckResult Success(
        string formTitle, string viewUrl, string responseUrl, List<GoogleFormField> fields)
    {
        return new GoogleFormCheckResult
        {
            IsValid = true,
            FormTitle = formTitle,
            ViewUrl = viewUrl,
            ResponseUrl = responseUrl,
            Fields = fields
        };
    }

    public static GoogleFormCheckResult Failure(string errorMessage)
    {
        return new GoogleFormCheckResult
        {
            IsValid = false,
            ErrorMessage = errorMessage
        };
    }
}
