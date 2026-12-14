using System.Text.Json;
using System.Text.RegularExpressions;

namespace StajEvrakSistemi.Services.GoogleForm;

// Google Form sayfasının HTML'inden form başlığını ve soruların entry ID'lerini çıkarır
// Google, formdaki soruları sayfanın içinde FB_PUBLIC_LOAD_DATA_ adlı bir değişkende JSON olarak tutar
// Her soru:  [soruId, "Başlık", açıklama, tip, [[entryId, seçenekler, zorunlu(1/0), ...], ...]]
public static class GoogleFormParser
{
    private static readonly Regex LoadDataRegex = new(
        @"FB_PUBLIC_LOAD_DATA_\s*=\s*(\[.*?\])\s*;\s*</script>",
        RegexOptions.Singleline);

    // FB_PUBLIC_LOAD_DATA_ bulunamazsa yedek yöntem: HTML'deki name="entry.123" alanları
    private static readonly Regex EntryInputRegex = new(@"name=""entry\.(\d+)", RegexOptions.IgnoreCase);

    public static (string Title, List<GoogleFormField> Fields) Parse(string html)
    {
        Match match = LoadDataRegex.Match(html);
        if (match.Success)
        {
            try
            {
                using JsonDocument doc = JsonDocument.Parse(match.Groups[1].Value);
                return ParseLoadData(doc.RootElement);
            }
            catch (JsonException)
            {
                // JSON okunamadıysa aşağıdaki yedek yönteme düşülür
            }
        }

        return ("", ParseEntryInputs(html));
    }

    private static (string, List<GoogleFormField>) ParseLoadData(JsonElement root)
    {
        var fields = new List<GoogleFormField>();

        // Önce formun üstünde görünen başlık, yoksa Drive'daki dosya adı
        string title = GetString(At(At(root, 1), 8)) ?? GetString(At(root, 3)) ?? "";

        JsonElement? items = At(At(root, 1), 1);
        if (items is not { ValueKind: JsonValueKind.Array })
            return (title, fields);

        foreach (JsonElement item in items.Value.EnumerateArray())
        {
            string questionTitle = GetString(At(item, 1)) ?? "(başlıksız soru)";
            var type = ToQuestionType(At(item, 3));

            // Başlık, bölüm ayırıcı, resim gibi öğelerin cevap alanı yoktur
            JsonElement? answers = At(item, 4);
            if (answers is not { ValueKind: JsonValueKind.Array })
                continue;

            var answerList = answers.Value.EnumerateArray().ToList();
            foreach (JsonElement answer in answerList)
            {
                JsonElement? idElement = At(answer, 0);
                if (idElement is not { ValueKind: JsonValueKind.Number })
                    continue;

                bool required = At(answer, 2) is { ValueKind: JsonValueKind.Number } r && r.GetInt32() == 1;

                // Tablo sorularında her satır ayrı bir entry'dir, satır adını başlığa ekleriz
                string fieldTitle = questionTitle;
                if (answerList.Count > 1)
                {
                    string? rowName = GetString(At(At(answer, 3), 0));
                    if (!string.IsNullOrWhiteSpace(rowName))
                        fieldTitle = $"{questionTitle} [{rowName}]";
                }

                fields.Add(new GoogleFormField(
                    "entry." + idElement.Value.GetRawText(),
                    fieldTitle,
                    type,
                    required));
            }
        }

        return (title, fields);
    }

    private static List<GoogleFormField> ParseEntryInputs(string html)
    {
        return EntryInputRegex.Matches(html)
            .Select(m => "entry." + m.Groups[1].Value)
            .Distinct()
            .Select(id => new GoogleFormField(id, "(başlık okunamadı)", GoogleFormQuestionType.Unknown, false))
            .ToList();
    }

    private static GoogleFormQuestionType ToQuestionType(JsonElement? element)
    {
        if (element is { ValueKind: JsonValueKind.Number } e
            && Enum.IsDefined(typeof(GoogleFormQuestionType), e.GetInt32()))
        {
            return (GoogleFormQuestionType)e.GetInt32();
        }
        return GoogleFormQuestionType.Unknown;
    }

    // Dizinin index'inci elemanını güvenli şekilde döndürür, yoksa null
    private static JsonElement? At(JsonElement? element, int index)
    {
        if (element is not { ValueKind: JsonValueKind.Array } array)
            return null;
        return index < array.GetArrayLength() ? array[index] : null;
    }

    private static string? GetString(JsonElement? element)
    {
        return element is { ValueKind: JsonValueKind.String } s ? s.GetString() : null;
    }
}
