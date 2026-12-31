using System.Linq;
using System.Reflection;
using SabberStoneCore.Enums;
using SabberStoneCore.Loader;
using SabberStoneCore.Model;

// 用同一张卡对照构筑判定和冻结的随机池成员，防止轮换改掉历史候选。
internal static class AuditRotationProof
{
    [GroupProof("audit-rotation")]
    internal static void Run()
    {
        var current = Cards.FromId("BE_004");
        var rotated = Cards.FromId("ULD_003");
        var original = Cards.FromId("CS2_029");
        Proof.Check(current.PoolMode == CardPoolMode.Standard && rotated.PoolMode == CardPoolMode.Wild,
            "BE_004 and ULD_003 must represent opposite sides of the configured rotation");
        Proof.Check(Cards.IsFormatLegal(current, FormatType.FT_WILD) && Cards.IsFormatLegal(rotated, FormatType.FT_WILD),
            "Wild admits both the current and the rotated card");
        Proof.Check(Cards.IsFormatLegal(original, FormatType.FT_WILD) &&
            !Cards.IsFormatLegal(original, FormatType.FT_CLASSIC) &&
            !Cards.IsFormatLegal(current, FormatType.FT_CLASSIC) && !Cards.IsFormatLegal(rotated, FormatType.FT_CLASSIC),
            "Classic rejects ordinary printings, including the original Fireball");

        Proof.Check(LeagueSim.CommandLine.Parse(new[] { "--format", "standard" }).Format == FormatType.FT_STANDARD
            && LeagueSim.CommandLine.Parse(new[] { "--format", "wild" }).Format == FormatType.FT_WILD,
            "constructed match formats");
        bool rejected = false;
        try { SabberStoneCore.Actions.DeckbuildingRules.ValidateConstructed(new[] { rotated }, null, FormatType.FT_STANDARD, rotated.Class); }
        catch (InvalidOperationException error) { rejected = error.Message.Contains(rotated.Id); }
        Proof.Check(rejected, "rotation applies at constructed deck intake");
        var legal = Cards.All.Where(c => c.Class == CardClass.NEUTRAL && c.Type == CardType.MINION
            && Cards.IsFormatLegal(c, FormatType.FT_STANDARD) && !SabberStoneCore.Actions.DeckbuildingRules.HasSideboard(c.Id))
            .DistinctBy(c => c.Identity).Take(30).ToList();
        SabberStoneCore.Actions.DeckbuildingRules.ValidateConstructed(legal, null, FormatType.FT_STANDARD, CardClass.MAGE);
        var deck = ProofScaffold.SmokeDeck("HERO_08", "standard", legal.Select(c => (c.Id, 1)).ToArray());
        var spec = new LeagueSim.GameSpec(deck, deck, 1) { Format = FormatType.FT_STANDARD, Shuffled = false };
        var standard = LeagueSim.Runner.NewGame(spec);
        Proof.Check(standard.FormatType == FormatType.FT_STANDARD && standard.PoolFormat == SabberStoneCore.Config.GenerationFormat.Standard,
            "standard deck must start with the standard generation policy");
        var pool = Cards.RandomPool(standard).All;
        Proof.Check(pool.Any(c => c.Id == current.Id) && pool.All(c => Cards.IsFormatLegal(c, FormatType.FT_STANDARD))
            && pool.Select(c => c.Identity).Distinct().Count() == pool.Count,
            "live Standard generation admits BE_004, excludes rotated printings and has unique identities");
        var restored = Game.LoadSnapshot(standard.SaveSnapshot());
        Proof.Check(restored.OfflinePools.Hash == standard.OfflinePools.Hash
            && Cards.RandomPool(restored).All.Select(c => c.Id).SequenceEqual(pool.Select(c => c.Id)),
            "standard generation keeps the same candidates and order across snapshots");
        Proof.Check(OfflinePoolManifest.ValidateInstalled(OfflinePoolManifest.Installed.PolicyVersion,
            OfflinePoolManifest.Installed.Hash) == OfflinePoolManifest.Installed, "historical pool remains loadable");
        CheckClassicPrinting(original);

        var legacy = Cards.FormatTypeCards(FormatType.FT_STANDARD);
        Proof.Check(legacy.Any(c => c.Id == rotated.Id) && !legacy.Any(c => c.Id == current.Id),
            "The frozen Standard generation pool retains ULD_003 and excludes BE_004");

        bool currentLegal = Cards.IsFormatLegal(current, FormatType.FT_STANDARD);
        bool rotatedLegal = Cards.IsFormatLegal(rotated, FormatType.FT_STANDARD);
        Proof.Check(currentLegal && !rotatedLegal,
            $"Standard must admit BE_004 and reject ULD_003, got BE_004={currentLegal}, ULD_003={rotatedLegal}");
    }

    private static void CheckClassicPrinting(Card original)
    {
        var printing = new Card("VAN_CS2_029", 0, new[] {
            new Tag(GameTag.CARD_SET, (int)CardSet.VANILLA),
            new Tag(GameTag.CARDTYPE, (int)CardType.SPELL),
            new Tag(GameTag.COLLECTIBLE, 1)
        }, new Dictionary<PlayReq, int>(), Array.Empty<string>(), Array.Empty<Tag>());
        printing.UseBehaviourFrom(original);

        // 目录通常为空。只在此断言期间补一条目录成员，让公开入口读取真实的成员查询。
        var field = typeof(ClassicMatchCatalog).GetField("Ids", BindingFlags.Static | BindingFlags.NonPublic);
        var membership = field?.GetValue(null) as Lazy<HashSet<string>>;
        Proof.Check(membership != null, "Classic membership lookup is available");
        var ids = membership.Value;
        bool added = ids.Add(printing.Id);
        try
        {
            Proof.Check(Cards.IsFormatLegal(printing, FormatType.FT_CLASSIC), "Classic admits the Classic Fireball printing");
            Proof.Check(!Cards.IsFormatLegal(printing, FormatType.FT_STANDARD), "Standard excludes the Classic Fireball printing");
            Proof.Check(!Cards.IsFormatLegal(printing, FormatType.FT_WILD), "Wild excludes the Classic Fireball printing");
        }
        finally
        {
            if (added) ids.Remove(printing.Id);
        }
    }
}
