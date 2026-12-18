namespace ArenaRE;

/// <summary>Extracts all typed runtime metadata catalogs from a verified unpacked ACD.EXE image.</summary>
public static class ExeDataExtractor
{
    /// <summary>Extracts all runtime metadata catalogs from <paramref name="image"/>.</summary>
    public static ExeDataCatalog Extract(AcdImage image)
    {
        var core = new ExeCoreCatalogExtractor();
        var combatMagic = new ExeCombatMagicTablesExtractor();
        var itemsWorld = new ExeItemsWorldTablesExtractor();
        var encTextShop = new ExeEncountersTextShopTablesExtractor();

        var domains = new ExeDomainCatalogs(
            new ExeMediaExtractor().Extract(image),
            new ExeWorldDomainExtractor().Extract(image),
            new ExeLevelSimExtractor().Extract(image),
            new ExeUiScreenExtractor().Extract(image));
        var tables = new ExeGameTables(
            combatMagic.ExtractCombatTables(image),
            combatMagic.ExtractMagicTables(image),
            itemsWorld.ExtractItemTables(image),
            itemsWorld.ExtractWorldTables(image),
            encTextShop.ExtractEncounterTables(image),
            encTextShop.ExtractTextTables(image),
            encTextShop.ExtractShopTables(image),
            domains);
        return new(
            core.ExtractBsaArchiveName(image),
            core.ExtractBsaEncryption(image),
            core.ExtractTitleSequence(image),
            core.ExtractTrigTables(image),
            core.ExtractFontNames(image),
            core.ExtractCharacters(image),
            core.ExtractCalendar(image),
            tables);
    }
}
