using System;
using System.Collections.Generic;
using System.Data.Common;
using System.Text;
using Microsoft.Extensions.Configuration;

namespace Ortak
{
    /// <summary>
    /// Depoda durmayan sırlar (imza anahtarı, veritabanı şifresi) ortam değişkeniyle gelir. Eksikse servis yarım açılmaz:
    /// nedenini yazıp kapanır. Değerin kendisi hiçbir iletide geçmez. Dosya, kullanan her projeye bağlantı olarak eklenir.
    /// </summary>
    public static class ZorunluAyar
    {
        /// <summary>HMAC-SHA256 için en az anahtar boyu; kısası giriş anında hata verirdi.</summary>
        public const int EnKisaAnahtar = 32;

        public static void Denetle(IConfiguration ayar, string servis, bool imza = false, bool veritabani = false)
        {
            var eksikler = new List<string>();
            if (imza && ImzaSorunu(ayar["Jwt:SigningKey"]) is { } i) eksikler.Add(i);
            if (veritabani && VeritabaniSorunu(ayar.GetConnectionString("DatabaseConnection")) is { } v) eksikler.Add(v);
            if (eksikler.Count > 0) throw new InvalidOperationException($"{servis} açılmıyor. {string.Join(" ", eksikler)}");
        }

        private static string? ImzaSorunu(string? anahtar) =>
            string.IsNullOrWhiteSpace(anahtar) ? "İmza anahtarı boş: Jwt__SigningKey ortam değişkeni (.env: JWT_SIGNING_KEY) verilmeli."
            : Encoding.UTF8.GetByteCount(anahtar) < EnKisaAnahtar ? $"İmza anahtarı çok kısa: en az {EnKisaAnahtar} karakter olmalı."
            : null;

        private static string? VeritabaniSorunu(string? baglanti)
        {
            if (string.IsNullOrWhiteSpace(baglanti)) return "Veritabanı bağlantısı boş: ConnectionStrings__DatabaseConnection ortam değişkeni verilmeli.";
            var b = new DbConnectionStringBuilder();
            try { b.ConnectionString = baglanti; }
            catch (ArgumentException) { return "Veritabanı bağlantısı okunamadı; şifrede ; ya da tırnak olabilir."; }
            // Windows girişiyle bağlanan yerel kurulumda kullanıcı ve şifre yoktur.
            return Dolu(b, "User ID", "UID", "User") && !Dolu(b, "Password", "PWD") ? "Veritabanı şifresi boş: .env içinde SA_PASSWORD verilmeli." : null;
        }

        private static bool Dolu(DbConnectionStringBuilder b, params string[] adlar)
        {
            foreach (var ad in adlar)
                if (b.TryGetValue(ad, out var d) && !string.IsNullOrWhiteSpace(d?.ToString())) return true;
            return false;
        }
    }
}
