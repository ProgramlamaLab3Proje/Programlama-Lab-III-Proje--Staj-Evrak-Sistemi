namespace StajEvrakSistemi.Services.GoogleForm;

// Öğrencinin girdiği Google Form bağlantısını uçtan uca kontrol eder:
//  1- Biçim kontrolü (docs.google.com/forms veya forms.gle)
//  2- Erişim kontrolü (sayfa açılıyor mu, oturum açma istiyor mu, form kapalı mı)
//  3- Sorular ve entry ID'lerinin çıkarılması
// HttpClient, Program.cs'de AddHttpClient<GoogleFormService>() ile verilir
public class GoogleFormService
{
    private readonly HttpClient _httpClient;

    public GoogleFormService(HttpClient httpClient)
    {
        _httpClient = httpClient;
    }

    public async Task<GoogleFormCheckResult> CheckAsync(string? url, CancellationToken cancellationToken = default)
    {
        // 1- Biçim
        string? formatError = GoogleFormUrlValidator.CheckFormat(url);
        if (formatError != null)
            return GoogleFormCheckResult.Failure(formatError);

        // 2- Erişim (forms.gle kısa bağlantıları yönlendirme ile docs.google.com'a gider)
        HttpResponseMessage response;
        try
        {
            response = await _httpClient.GetAsync(url!.Trim(), cancellationToken);
        }
        catch (TaskCanceledException)
        {
            return GoogleFormCheckResult.Failure("Forma bağlanılamadı: istek zaman aşımına uğradı.");
        }
        catch (HttpRequestException)
        {
            return GoogleFormCheckResult.Failure("Forma bağlanılamadı. İnternet bağlantısını ve adresi kontrol ediniz.");
        }

        using (response)
        {
            Uri? finalUri = response.RequestMessage?.RequestUri;
            string finalHost = finalUri?.Host.ToLowerInvariant() ?? "";
            string finalPath = finalUri?.AbsolutePath ?? "";

            if (finalHost == "accounts.google.com")
            {
                return GoogleFormCheckResult.Failure(
                    "Bu form oturum açmayı gerektiriyor. Form ayarlarında \"Oturum açmayı gerektir\" seçeneği kapatılmalıdır.");
            }

            if (finalHost != "docs.google.com" || !finalPath.StartsWith("/forms/", StringComparison.OrdinalIgnoreCase))
            {
                return GoogleFormCheckResult.Failure("Bağlantı bir Google Form sayfasına yönlenmiyor.");
            }

            if (finalPath.Contains("/closedform", StringComparison.OrdinalIgnoreCase))
            {
                return GoogleFormCheckResult.Failure("Bu form artık yanıt kabul etmiyor.");
            }

            if (!response.IsSuccessStatusCode)
            {
                return GoogleFormCheckResult.Failure(
                    $"Form açılamadı (HTTP {(int)response.StatusCode}). Bağlantının doğru ve formun herkese açık olduğundan emin olunuz.");
            }

            string html = await response.Content.ReadAsStringAsync(cancellationToken);

            // 3- Sorular
            var (title, fields) = GoogleFormParser.Parse(html);
            if (fields.Count == 0)
            {
                return GoogleFormCheckResult.Failure("Formda doldurulabilecek bir soru bulunamadı.");
            }

            string viewUrl = BuildUrl(finalUri!, "viewform");
            string responseUrl = BuildUrl(finalUri!, "formResponse");

            return GoogleFormCheckResult.Success(title, viewUrl, responseUrl, fields);
        }
    }

    // .../viewform veya .../formResponse sonekini istenen sonekle değiştirir
    private static string BuildUrl(Uri formUri, string suffix)
    {
        string path = formUri.AbsolutePath.TrimEnd('/');
        foreach (string known in new[] { "/viewform", "/formResponse" })
        {
            if (path.EndsWith(known, StringComparison.OrdinalIgnoreCase))
            {
                path = path[..^known.Length];
                break;
            }
        }
        return $"https://docs.google.com{path}/{suffix}";
    }
}
