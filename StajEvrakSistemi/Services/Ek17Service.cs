using ClosedXML.Excel;
using StajEvrakSistemi.Models;

namespace StajEvrakSistemi.Services;

// tamamlanan başvurulardan ek-17 excel dosyası üreten servis
// boş şablonu açar başlığı, öğrenci satırlarını ve alt kısmı doldurup dosyayı byte dizisi olarak döndürür
public class Ek17Service
{
    private const int FirstRow = 6;           // şablondaki ilk öğrenci satırı
    private const int RowCount = 17;  // hazır öğrenci satırı sayısı
    private const int DateRow = 27;           // tarih satırı
    private const int PreparedByRow = 29;     // alt kısımdaki "Adı-Soyadı:" satırı

    private readonly string _templatePath;

    // şablonun yolunu projenin ana klasörüne göre bulur
    public Ek17Service(IWebHostEnvironment environment)
    {
        _templatePath = Path.Combine(environment.ContentRootPath, "Templates", "ek-17.xlsx");
    }

    public byte[] Generate(List<StudentRecord> records, string preparedBy)
    {
        using var workbook = new XLWorkbook(_templatePath);
        IXLWorksheet sheet = workbook.Worksheet(1);

        // şablonda var olan satırdan daha fazla başvuru varsa son satırın altına yeni satırlar ekler
        // eklenen satır sayısı kadar alt kısım da aşağı kaydırılır
        int extraRows = 0;
        if (records.Count > RowCount)
        {
            extraRows = records.Count - RowCount;
            sheet.Row(FirstRow + RowCount - 1).InsertRowsBelow(extraRows);
        }

        // başlıktaki bölüm ve dönem, listede ilk dolu bulunan başvurudan alınır
        string department = "……………";   // hiçbiri dolu değilse şablondaki noktalar kalır
        string term = "……-……";

        foreach (StudentRecord r in records)
        {
            if (!string.IsNullOrWhiteSpace(r.Department))
            {
                department = r.Department;
                break;
            }
        }

        foreach (StudentRecord r in records)
        {
            if (!string.IsNullOrWhiteSpace(r.Term))
            {
                term = r.Term;
                break;
            }
        }

        sheet.Cell("B2").Value = $"KOCAELİ ÜNİVERSİTESİ {department.ToUpper()} BÖLÜMÜ";
        sheet.Cell("B3").Value = $"{term.ToUpper()}   EĞİTİM ÖĞRETİM DÖNEMİ STAJ BAŞVURU LİSTESİ";

        for (int i = 0; i < records.Count; i++)
        {
            StudentRecord r = records[i];
            IXLRow row = sheet.Row(FirstRow + i);

            row.Cell("B").Value = i + 1;                                  // sıra no
            row.Cell("C").Value = r.Name;                                 // adı
            row.Cell("D").Value = r.Surname;                              // soyadı
            row.Cell("E").Value = FormatNationalId(r);                    // tc no uyruğu
            row.Cell("F").Value = r.BirthDate.ToString("dd.MM.yyyy");     // doğum tarihi
            row.Cell("G").Value = r.HealthAssistanceStatusNumber?.ToString() ?? "";   // sağlık yardım statüsü
            row.Cell("H").Value = r.InternshipStartDate?.ToString("dd.MM.yyyy") ?? ""; // staj başlangıç
            row.Cell("I").Value = r.InternshipEndDate?.ToString("dd.MM.yyyy") ?? "";   // staj bitiş
            row.Cell("J").Value = r.InternshipDays?.ToString() ?? "";     // staj yaptığı gün sayısı
            row.Cell("K").Value = "";                                     // devam etmediği günler başvuru anında bilinmez
            row.Cell("L").Value = r.IsAbroad ? "E" : "H";                 // yurtdışı stajı mı
            row.Cell("M").Value = JoinNonEmpty(" - ", r.CompanyName, r.CompanyAddress); // işletme adı ve adresi
        }

        sheet.Cell(DateRow + extraRows, "C").Value = $"Tarih : {DateTime.Today:dd.MM.yyyy}";
        sheet.Cell(PreparedByRow + extraRows, "C").Value = $"Adı-Soyadı: {preparedBy}";

        // dosyayı diske yazmadan hafızada oluşturup döndürür
        using var stream = new MemoryStream();
        workbook.SaveAs(stream);
        return stream.ToArray();
    }

    // yabancı uyruk kontrolü yapar, uyruğu da yazar
    private static string FormatNationalId(StudentRecord r)
    {
        return r.NationalId.StartsWith("99")
            ? $"{r.NationalId} / {r.Nationality}"
            : r.NationalId;
    }

    // boş olmayan değerleri aralarına ayraç koyarak birleştirir
    private static string JoinNonEmpty(string separator, params string?[] values)
    {
        return string.Join(separator, values.Where(v => !string.IsNullOrWhiteSpace(v)));
    }
}