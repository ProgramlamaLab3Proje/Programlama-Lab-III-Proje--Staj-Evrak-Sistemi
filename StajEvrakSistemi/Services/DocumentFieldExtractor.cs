using System.Text.RegularExpressions;

namespace StajEvrakSistemi.Services;

// Belgeden çıkarılan bilgileri tutar.
public class ExtractedStudentFields
{
    // ----- Öğrenci -----
    public string? TcKimlikNo { get; set; }
    public string? Nationality { get; set; }          // "T.C." veya yabancı uyruk
    public string? Department { get; set; }
    public string? FullName { get; set; }
    public string? PreviousInternshipDays { get; set; }
    public string? StudentNumber { get; set; }
    public string? BirthDate { get; set; }
    public string? AcademicYear { get; set; }
    public string? Email { get; set; }
    public string? Phone { get; set; }
    public string? Address { get; set; }
    public string? HealthAssistanceStatus { get; set; } // işaretli kutucuğun numarası: "1"-"6"

    // ----- Staj yapılan yer -----
    public string? FirmName { get; set; }
    public string? IsAbroad { get; set; }              // "E" / "H"
    public string? ServiceArea { get; set; }
    public string? StartDate { get; set; }
    public string? EndDate { get; set; }
    public string? FirmPhone { get; set; }
    public string? FirmFax { get; set; }               // boş bırakılabilir
    public string? InternshipDays { get; set; }
    public string? FirmEmail { get; set; }
    public string? WorksOnWeekends { get; set; }       // "E" / "H"
    public string? FirmWebsite { get; set; }
    public string? EmployeeCount { get; set; }
    public string? EngineerCount { get; set; }
    public string? IsPaid { get; set; }                // "E" / "H"
    public string? FirmAddress { get; set; }

    // ----- İşveren veya yetkili -----
    public string? EmployerName { get; set; }
    public string? EmployerTitle { get; set; }
    public string? EmployerEmail { get; set; }
    public string? EmployerPhone { get; set; }

    // ----- Onay alanları (boş olmaları gerekiyor) -----
    // Bilgisayarda yazılmış bir şey varsa burada görünür. El ile atılan imzalar görüntüden kontrol edilecek.
    public string? StudentApprovalText { get; set; }
    public string? AdvisorApprovalText { get; set; }
}

public static class DocumentFieldExtractor
{
    // Staj yapılan yer bölümündeki etiketler (alan adı → etiketin regex'i)
    private static readonly Dictionary<string, string> FirmLabels = new()
    {
        ["FirmName"] = @"Adı",
        ["IsAbroad"] = @"Yurtdışı\s*Stajı\s*mı\s*\?\s*\(\s*E\s*/\s*H\s*\)",
        ["ServiceArea"] = @"Hizmet\s*Alanı",
        ["StartDate"] = @"Staj\s*Başlama\s*Tarihi",
        ["FirmPhone"] = @"Telefon\s*No",
        ["EndDate"] = @"Staj\s*Bitiş\s*Tarihi",
        ["FirmFax"] = @"Fax\s*No",
        ["InternshipDays"] = @"Staj\s*Gün\s*Sayısı",
        ["FirmEmail"] = @"E-Posta\s*Adresi",
        ["WorksOnWeekends"] = @"Hafta\s*Sonu\s*Çalışılıyor\s*mu\s*\?\s*\(\s*E\s*/\s*H\s*\)",
        ["FirmWebsite"] = @"Web\s*Adresi",
        ["EmployeeCount"] = @"Çalışan\s*Sayısı",
        ["EngineerCount"] = @"Mühendis\s*Sayısı",
        ["IsPaid"] = @"Ücret\s*Alıyor\s*mu\s*\?\s*\(\s*E\s*/\s*H\s*\)\s*-?\s*(\(\*\*\))?",
        ["FirmAddress"] = @"Adres\s*Bilgisi"
    };

    // İşveren bölümündeki etiketler. "İmza / Kaşe"nin değeri yok (görüntüden kontrol edilecek),
    // sadece bir önceki alanın nerede bittiğini bulmak için listede.
    private static readonly Dictionary<string, string> EmployerLabels = new()
    {
        ["EmployerName"] = @"Adı\s*Soyadı",
        ["EmployerTitle"] = @"Görev\s*/\s*Unvanı",
        ["SignatureStamp"] = @"İmza\s*/\s*Kaşe",
        ["EmployerEmail"] = @"E-Posta\s*adresi",
        ["EmployerPhone"] = @"Telefon\s*No"
    };


    // Öğrenci onayı kutusunda basılı olan cümle. Fotoğraflarda OCR bu cümleyi danışman
    // kısmıyla karıştırabiliyor, bu yüzden onay alanlarını kontrol etmeden önce siliyoruz.
    private const string PrintedApprovalSentence =
        "Belge üzerindeki bilgilerin doğru olduğunu bildirir, staj yapacağım firmanın iş yeri " +
        "kurallarına uyacağımı, öğrencilik sıfatına yakışmayan hiçbir eylem ve fiilde " +
        "bulunmayacağıma, üniversitem ve fakültem adına iyi bir çalışma sergileyeceğimi arz ederim";

    // Basılı cümlenin kelimelerini metinden tek tek siler, geriye elle yazılanlar kalır.
    private static string RemovePrintedApprovalWords(string text)
    {
        foreach (string word in PrintedApprovalSentence.Split(' '))
        {
            string clean = word.Trim(',', '.');
            text = Regex.Replace(text, @"\b" + Regex.Escape(clean) + @"\b[,.]?", "", RegexOptions.IgnoreCase);
        }

        return text;
    }

    public static ExtractedStudentFields ExtractStudentFields(string text)
    {
        var fields = new ExtractedStudentFields();

        // ================= ÖĞRENCİ BÖLÜMÜ =================

        string tcSection = ExtractBetweenLabels(
            text,
            @"T\.C\.\s*KİMLİK\s*NO\s*/\s*UYRUĞU",
            @"BÖLÜMÜ"
        ) ?? string.Empty;

        // OCR el yazısındaki rakamları bazen parçalara ayırıyor ("3847 2910510"),
        // bu yüzden iki rakam arasındaki boşlukları siliyoruz
        tcSection = Regex.Replace(tcSection, @"(?<=\d)\s+(?=\d)", "");

        // uzunluğa burada bakmıyoruz: 10 ya da 12 haneli yazılmışsa da okunsun,
        // hane sayısı hatasını TcValidator versin ve ekranda belgede ne yazdığı görünsün
        var tcMatch = Regex.Match(tcSection, @"\d+");
        fields.TcKimlikNo = tcMatch.Success ? tcMatch.Value : null;

        // "38472910510 / T.C." → eğik çizgiden sonrası uyruk
        var nationalityMatch = Regex.Match(tcSection, @"\d+\s*/\s*(.+)");
        fields.Nationality = nationalityMatch.Success
            ? nationalityMatch.Groups[1].Value.Trim()
            : null;

        // Giriş paragrafında "Bölümünde" kelimesi geçtiği için bölüm ve önceki staj günü
        // sadece öğrenci tablosunun içinde aranıyor.
        string studentSection = ExtractBetweenLabels(
            text,
            @"ÖĞRENCİNİN",
            @"STAJ\s*YAPILAN\s*YERİN"
        ) ?? string.Empty;

        fields.Department = ExtractBetweenLabels(
            studentSection,
            @"BÖLÜMÜ",
            @"ADI\s*SOYADI"
        );

        fields.PreviousInternshipDays = ExtractBetweenLabels(
            studentSection,
            @"DAHA\s*ÖNCE\s*YAPTIĞI\s*STAJ\s*GÜN\s*SAYISI",
            @"DOĞUM\s*TARİHİ"
        );

        fields.FullName = ExtractBetweenLabels(
            text,
            @"ADI\s*SOYADI",
            @"DAHA\s*ÖNCE\s*YAPTIĞI\s*STAJ\s*GÜN\s*SAYISI"
        );

        fields.BirthDate = ExtractBetweenLabels(
            text,
            @"DOĞUM\s*TARİHİ",
            @"ÖĞRETİM\s*YILI"
        );

        fields.AcademicYear = ExtractBetweenLabels(
            text,
            @"ÖĞRETİM\s*YILI",
            @"ÖĞRENCİ\s*NUMARASI"
        );

        fields.StudentNumber = ExtractBetweenLabels(
            text,
            @"ÖĞRENCİ\s*NUMARASI",
            @"E-POSTA\s*ADRESİ"
        );

        string contactSection = ExtractBetweenLabels(
            text,
            @"E-POSTA\s*ADRESİ\s*/?\s*TELEFON\s*NO",
            @"İKAMETGÂH\s*ADRESİ"
        ) ?? string.Empty;

        var emailMatch = Regex.Match(contactSection, @"[\w.%+-]+@[\w.-]+");
        fields.Email = emailMatch.Success ? emailMatch.Value : null;

        var phoneMatch = Regex.Match(contactSection, @"\+?\d[\d\s().-]*\d");
        fields.Phone = phoneMatch.Success ? phoneMatch.Value.Trim() : null;

        fields.Address = ExtractBetweenLabels(
            text,
            @"İKAMETGÂH\s*ADRESİ",
            @"SAĞLIK\s*YARDIM\s*STATÜSÜ"
        );

        // Sağlık yardım statüsü: "1-☐2-☒ 3-☐..." → işaretli kutunun numarası
        // Fotoğraflarda Azure OCR işaretli kutuyu "2- :selected:" şeklinde yazıyor
        var healthMatch = Regex.Match(text, @"([1-6])\s*-\s*(?:[☒☑✓✔■]|:selected:)");
        fields.HealthAssistanceStatus = healthMatch.Success ? healthMatch.Groups[1].Value : null;

        // ================= STAJ YAPILAN YER =================

        string firmSection = ExtractBetweenLabels(
            text,
            @"STAJ\s*YAPILAN\s*YERİN",
            @"İŞVEREN\s*VEYA\s*YETKİLİNİN"
        ) ?? string.Empty;

        var firm = ExtractLabeledValues(firmSection, FirmLabels);

        fields.FirmName = firm["FirmName"];
        fields.IsAbroad = firm["IsAbroad"];
        fields.ServiceArea = firm["ServiceArea"];
        fields.StartDate = firm["StartDate"];
        fields.FirmPhone = firm["FirmPhone"];
        fields.EndDate = firm["EndDate"];
        fields.FirmFax = firm["FirmFax"];
        fields.InternshipDays = firm["InternshipDays"];
        fields.FirmEmail = firm["FirmEmail"];
        fields.WorksOnWeekends = firm["WorksOnWeekends"];
        fields.FirmWebsite = firm["FirmWebsite"];
        fields.EmployeeCount = firm["EmployeeCount"];
        fields.EngineerCount = firm["EngineerCount"];
        fields.IsPaid = firm["IsPaid"];
        fields.FirmAddress = firm["FirmAddress"];

        // ================= İŞVEREN =================

        string employerSection = ExtractBetweenLabels(
            text,
            @"İŞVEREN\s*VEYA\s*YETKİLİNİN",
            @"ÖĞRENCİNİN\s*ONAYI"
        ) ?? string.Empty;

        var employer = ExtractLabeledValues(employerSection, EmployerLabels);

        fields.EmployerName = employer["EmployerName"];
        fields.EmployerTitle = employer["EmployerTitle"];
        fields.EmployerEmail = employer["EmployerEmail"];
        fields.EmployerPhone = employer["EmployerPhone"];

        // ================= ONAY ALANLARI =================

        // Öğrenci onayı: "...arz ederim Tarih: ... İmza: ..." kısmı. Etiketleri silince bir şey kalıyorsa doldurulmuş demektir.
        string? studentApproval = ExtractBetweenLabels(text, @"arz\s*ederim", @"Adı\s*:");
        fields.StudentApprovalText = RemoveLabels(studentApproval, @"(Tarih|İmza)\s*:");

        // Danışman onayı: "Adı: Soyadı: Tarih: İmza:" kısmı.
        // PDF'te bu kısım sayfanın sonunda, Word'de ise arkasından "ÖNEMLİ NOT" paragrafı geliyor.
        // Bu yüzden ya "ÖNEMLİ NOT"a ya da metnin sonuna kadar okuyoruz.
        var advisorMatch = Regex.Match(
            text,
            @"Adı\s*:(.*?)(?=ÖNEMLİ\s*NOT|$)",
            RegexOptions.IgnoreCase | RegexOptions.Singleline);
                fields.AdvisorApprovalText = advisorMatch.Success
            ? RemoveLabels(
                RemovePrintedApprovalWords(advisorMatch.Groups[1].Value),
                @"(Adı|Soyadı|Tarih|İmza)\s*:")
            : null;

        return fields;
    }

    // Bir bölümdeki etiketlerin değerlerini okur.
    // Her etiketin değeri: kendisinden sonra gelen ilk etikete kadar olan metin.
    // Böylece satırların sırası değişse de (ör. OCR çıktısında) değerler doğru etikete bağlanır.
    private static Dictionary<string, string?> ExtractLabeledValues(
        string sectionText,
        Dictionary<string, string> labels)
    {
        // her etiketin bölümdeki ilk konumunu bul
        var positions = new List<(string Key, int Start, int End)>();

        foreach (var label in labels)
        {
            var match = Regex.Match(sectionText, label.Value, RegexOptions.IgnoreCase);
            if (match.Success)
                positions.Add((label.Key, match.Index, match.Index + match.Length));
        }

        positions.Sort((a, b) => a.Start.CompareTo(b.Start));

        var result = labels.Keys.ToDictionary(key => key, key => (string?)null);

        for (int i = 0; i < positions.Count; i++)
        {
            int valueStart = positions[i].End;
            int valueEnd = i + 1 < positions.Count ? positions[i + 1].Start : sectionText.Length;

            if (valueEnd < valueStart)
                continue;

            string value = Regex.Replace(sectionText[valueStart..valueEnd], @"\s+", " ").Trim();
            result[positions[i].Key] = value.Length > 0 ? value : null;
        }

        return result;
    }

    // Etiketleri (ör. "Tarih:", "İmza:") silip geriye kalan metni döndürür. Bir şey kalmadıysa null.
    private static string? RemoveLabels(string? text, string labelPattern)
    {
        if (text == null)
            return null;

        string rest = Regex.Replace(text, labelPattern, "", RegexOptions.IgnoreCase).Trim();
        return rest.Length > 0 ? rest : null;
    }

    // İki alan başlığı arasındaki metni bulur.
    private static string? ExtractBetweenLabels(
        string text,
        string startLabel,
        string endLabel)
    {
        var match = Regex.Match(
            text,
            startLabel + @"\s*(.*?)\s*(?=" + endLabel + @")",
            RegexOptions.IgnoreCase | RegexOptions.Singleline
        );

        if (!match.Success)
            return null;

        // PDF'te satıra sığmayan değerler alt satıra bölünür (örn. "+90 532 123 \n45 67").
        // Arka arkaya gelen boşluk ve satır sonlarını tek boşluğa indiriyoruz.
        return Regex.Replace(match.Groups[1].Value, @"\s+", " ").Trim();
    }

    // OCR'da çok satırlı adres hücresi, yanındaki "Sağlık yardım statüsü" hücresiyle karışabiliyor
    // (Azure bazen adresin son satırını sağlık hücresinin arkasına yazıyor).
    // Bu yüzden adresi kelimelerin konumuna göre topluyoruz: "İKAMETGÂH ADRESİ" etiketinin sağında,
    // "SAĞLIK" etiketinin solunda ve "STAJ YAPILAN YERİN" başlığının üstünde kalan kelimeler.
    public static string? ExtractAddressByPosition(OcrResult ocr)
    {
        var words = ocr.Words;

        var label = words.FirstOrDefault(w => w.Text.StartsWith("İKAMETG"));
        if (label == null)
            return null;

        double h = label.Bottom - label.Top; // bir satırın yüksekliği

        var labelEnd = words.FirstOrDefault(w => w.Text.StartsWith("ADRES") && Math.Abs(w.Top - label.Top) < h);
        var healthLabel = words.FirstOrDefault(w => w.Text.StartsWith("SAĞLIK"));
        var nextSection = words.FirstOrDefault(w => w.Text.StartsWith("YAPILAN") && w.Top > label.Top);

        if (labelEnd == null || healthLabel == null || nextSection == null)
            return null;

        // adres hücresinin içinde kalan kelimeler, yukarıdan aşağıya
        var addressWords = words
            .Where(w => w.Left >= labelEnd.Right && w.Right <= healthLabel.Left &&
                        w.Top >= label.Top - h / 2 && w.Bottom <= nextSection.Top)
            .OrderBy(w => w.Top)
            .ToList();

        if (addressWords.Count == 0)
            return null;

        // aynı yükseklikteki kelimeleri bir satır sayıp her satırı soldan sağa diziyoruz
        var lines = new List<List<OcrWord>>();
        foreach (var word in addressWords)
        {
            if (lines.Count == 0 || word.Top > lines[^1][0].Top + h * 0.6)
                lines.Add(new List<OcrWord>());

            lines[^1].Add(word);
        }

        return string.Join(" ", lines.Select(line =>
            string.Join(" ", line.OrderBy(w => w.Left).Select(w => w.Text))));
    }
}