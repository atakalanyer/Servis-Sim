namespace ServisMap.City
{
    /// <summary>
    /// Görev haritasının (City) ölçek çarpanı. City kök objesi, arazi boyutu, level verileri (konum / rota / süre),
    /// kamera - sis mesafeleri hep bu değere göre ölçeklenir. Araç boyutu DEĞİŞMEZ (1:1) — yollar araca göre geniş kalır.
    ///
    /// Haritayı yeniden üretirsen (ServisMap ▸ Build City, ardından Generate Levels) bu değer otomatik uygulanır.
    /// Bu değeri değiştirirsen aynı menülerle yeniden üret; hazır level asset'leri LevelData.mapScale alanı sayesinde
    /// LevelScaler ile oranla düzeltilebilir.
    /// </summary>
    public static class CityScale
    {
        public const float Factor = 1.5f;
    }
}
