using StajEvrakSistemi.Models;

namespace StajEvrakSistemi.Services
{
    public class StatusService
    {
        private static readonly Dictionary<BelgeDurumu, List<BelgeDurumu>> _allowedTransitions = new Dictionary<BelgeDurumu, List<BelgeDurumu>>
        {
            { BelgeDurumu.Yuklendi, new List<BelgeDurumu> { BelgeDurumu.Inceleniyor } },
            { BelgeDurumu.Inceleniyor, new List<BelgeDurumu> { BelgeDurumu.Onaylandi, BelgeDurumu.Hatali_Eksik } },
            { BelgeDurumu.Onaylandi, new List<BelgeDurumu> { BelgeDurumu.Tamamlandi } },
            { BelgeDurumu.Hatali_Eksik, new List<BelgeDurumu> { BelgeDurumu.Yuklendi } }, // öğrenci düzeltilmiş belgeyi yükleyince durumlar baştan başlatılır
            { BelgeDurumu.Tamamlandi, new List<BelgeDurumu>() } // tamamlandıktan sonra başka bir duruma geçiş yok
        };

        // Geçiş mümkün mü? Sadece kontrol eder.
        public bool CanTransition(BelgeDurumu currentStatus, BelgeDurumu newStatus)
        {
            return _allowedTransitions.ContainsKey(currentStatus) && _allowedTransitions[currentStatus].Contains(newStatus);
        } // dictionaryde anahtar kontrolü ContainsKey ile yapılır. (Contains anahtar - değer çifti arar)

        // Geçiş geçerliyse statüyü değiştirir, değilse exception atar.
        public void Transition(StudentRecord record, BelgeDurumu newStatus)
        {
            if (CanTransition(record.Status, newStatus))
            {
                record.Status = newStatus;
            }
            else
            {
                throw new InvalidOperationException($"Dosya durumu bu geçişe uygun değil.");
            }
        }

    }
}
