namespace StajEvrakSistemi.Services.GoogleForm;

// forma cevap gönderiminin sonucunu tutar
public class GoogleFormSubmitResult
{
    public bool IsSuccess { get; private set; }
    public string ErrorMessage { get; private set; } = "";

    private GoogleFormSubmitResult() { }

    public static GoogleFormSubmitResult Success()
    {
        return new GoogleFormSubmitResult { IsSuccess = true };
    }

    public static GoogleFormSubmitResult Failure(string errorMessage)
    {
        return new GoogleFormSubmitResult { IsSuccess = false, ErrorMessage = errorMessage };
    }
}