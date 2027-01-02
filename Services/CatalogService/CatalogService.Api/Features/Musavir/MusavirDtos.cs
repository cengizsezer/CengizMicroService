namespace CatalogService.Api.Features.Musavir
{
    /// <summary>Sayfanın bütün verisi tek istekte: yıl değişimi, arama ve bölüm geçişi sunucuya gitmez.</summary>
    public sealed record MusavirDto(List<MusavirYilDto> Yillar, List<MusavirBolumDto> Bolumler, List<MusavirBelgeDto> Belgeler, List<MusavirKartDto> GenelKartlar);
    public sealed record MusavirYilDto(int Yil, decimal? YenidenDegerleme);
    public sealed record MusavirBolumDto(int Id, string Kod, string Ad, bool YenidenDegerleme, List<MusavirKartDto> Kartlar);
    public sealed record MusavirKartDto(int Id, string Baslik, bool Genis, int? IlkYil, MusavirKartTuru Tur, List<MusavirIcerikDto> Icerikler, List<MusavirKalemDto> Kalemler);
    public sealed record MusavirIcerikDto(int Yil, string Metin);
    public sealed record MusavirKalemDto(int Id, string Ad, string Madde, string? AnaAd, int? AnaSira, List<MusavirDegerDto> Degerler);
    public sealed record MusavirDegerDto(int Yil, decimal? Sayi, string? Metin, MusavirDurum? Durum, int? BelgeId);
    public sealed record MusavirBelgeDto(int Id, string Kod, int BolumId, int Yil, string Ad, string? ResmiGazete, string? Yururluk, string Adres,
        string? OncekiKarsilik, int? DosyaId, DateTime? DosyaUtc);
    public sealed record MusavirGecmisDto(int Yil, string? Eski, string? Yeni, MusavirDurum? EskiDurum, MusavirDurum? YeniDurum, string? Kullanici, DateTime ZamanUtc);

    /// <param name="Deger">Türkçe yazımla sayı (1.234,56) ya da metin; boş = tutar yok.</param>
    public sealed record MusavirDegerKaydetDto(string? Deger, MusavirDurum Durum, int? BelgeId);
    public sealed record MusavirIcerikKaydetDto(string? Metin);
    public sealed record MusavirYilEkleDto(int Yil, decimal? YenidenDegerleme);
    public sealed record MusavirBelgeKaydetDto(string? Kod, int BolumId, int Yil, string? Ad, string? ResmiGazete, string? Yururluk, string? Adres);
    public sealed record MusavirDosyaDto(int DosyaId);
}
