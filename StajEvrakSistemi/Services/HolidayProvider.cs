using StajEvrakSistemi.Models;

namespace StajEvrakSistemi.Services;

public static class HolidayProvider
{
    public static readonly List<Holiday> Holidays2026_2027 = new()
    {
        // 2025 Güz Dönemi
        new Holiday { Date = new DateTime(2025, 10, 28), Name = "Cumhuriyet Bayramı Arifesi", IsHalfDay = true },
        new Holiday { Date = new DateTime(2025, 10, 29), Name = "Cumhuriyet Bayramı", IsHalfDay = false },
        new Holiday { Date = new DateTime(2026, 1, 1), Name = "Yılbaşı", IsHalfDay = false },

        // 2026 Bahar Dönemi
        new Holiday { Date = new DateTime(2026, 3, 19), Name = "Ramazan Bayramı Arifesi", IsHalfDay = true },
        new Holiday { Date = new DateTime(2026, 3, 20), Name = "Ramazan Bayramı 1. Gün", IsHalfDay = false },
        new Holiday { Date = new DateTime(2026, 3, 21), Name = "Ramazan Bayramı 2. Gün", IsHalfDay = false },
        new Holiday { Date = new DateTime(2026, 3, 22), Name = "Ramazan Bayramı 3. Gün", IsHalfDay = false },
        new Holiday { Date = new DateTime(2026, 4, 23), Name = "Ulusal Egemenlik ve Çocuk Bayramı", IsHalfDay = false },
        new Holiday { Date = new DateTime(2026, 5, 1), Name = "Emek ve Dayanışma Günü", IsHalfDay = false },
        new Holiday { Date = new DateTime(2026, 5, 19), Name = "Atatürk'ü Anma, Gençlik ve Spor Bayramı", IsHalfDay = false },
        new Holiday { Date = new DateTime(2026, 5, 26), Name = "Kurban Bayramı Arifesi", IsHalfDay = true },
        new Holiday { Date = new DateTime(2026, 5, 27), Name = "Kurban Bayramı 1. Gün", IsHalfDay = false },
        new Holiday { Date = new DateTime(2026, 5, 28), Name = "Kurban Bayramı 2. Gün", IsHalfDay = false },
        new Holiday { Date = new DateTime(2026, 5, 29), Name = "Kurban Bayramı 3. Gün", IsHalfDay = false },
        new Holiday { Date = new DateTime(2026, 5, 30), Name = "Kurban Bayramı 4. Gün", IsHalfDay = false },

        // 2026 Yaz Dönemi
        new Holiday { Date = new DateTime(2026, 7, 15), Name = "Demokrasi ve Milli Birlik Günü", IsHalfDay = false },
        new Holiday { Date = new DateTime(2026, 8, 30), Name = "Zafer Bayramı", IsHalfDay = false },
        
        // 2026 Güz Dönemi
        new Holiday { Date = new DateTime(2026, 10, 28), Name = "Cumhuriyet Bayramı Arifesi", IsHalfDay = true },
        new Holiday { Date = new DateTime(2026, 10, 29), Name = "Cumhuriyet Bayramı", IsHalfDay = false },
        new Holiday { Date = new DateTime(2027, 1, 1), Name = "Yılbaşı", IsHalfDay = false },

        // 2027 Bahar Dönemi
        new Holiday { Date = new DateTime(2027, 3, 8), Name = "Ramazan Bayramı Arifesi", IsHalfDay = true },
        new Holiday { Date = new DateTime(2027, 3, 9), Name = "Ramazan Bayramı 1. Gün", IsHalfDay = false },
        new Holiday { Date = new DateTime(2027, 3, 10), Name = "Ramazan Bayramı 2. Gün", IsHalfDay = false },
        new Holiday { Date = new DateTime(2027, 3, 11), Name = "Ramazan Bayramı 3. Gün", IsHalfDay = false },
        new Holiday { Date = new DateTime(2027, 4, 23), Name = "Ulusal Egemenlik ve Çocuk Bayramı", IsHalfDay = false },
        new Holiday { Date = new DateTime(2027, 5, 1), Name = "Emek ve Dayanışma Günü", IsHalfDay = false },
        new Holiday { Date = new DateTime(2027, 5, 15), Name = "Kurban Bayramı Arifesi", IsHalfDay = true },
        new Holiday { Date = new DateTime(2027, 5, 16), Name = "Kurban Bayramı 1. Gün", IsHalfDay = false },
        new Holiday { Date = new DateTime(2027, 5, 17), Name = "Kurban Bayramı 2. Gün", IsHalfDay = false },
        new Holiday { Date = new DateTime(2027, 5, 18), Name = "Kurban Bayramı 3. Gün", IsHalfDay = false },
        new Holiday { Date = new DateTime(2027, 5, 19), Name = "Kurban Bayramı 4. Gün & 19 Mayıs", IsHalfDay = false },

        // 2027 Yaz Stajı Dönemi
        new Holiday { Date = new DateTime(2027, 7, 15), Name = "Demokrasi ve Milli Birlik Günü", IsHalfDay = false },
        new Holiday { Date = new DateTime(2027, 8, 30), Name = "Zafer Bayramı", IsHalfDay = false }
    };
}