using System;
using System.Linq;
using SabberStoneCore.Enums;
using SabberStoneCore.Loader;
using SabberStoneCore.Model;

// 卡牌别名（facts/league/aliases.json，Loader/CardAliases.cs 装载）：硬币的各印制版、皮肤英雄、皮肤技能，
// 在引擎里归一成正主那一个 Card 对象（负责人 2026-12-18 定）。别名不是一张卡：注册表里删掉它的键，
// All、各类池、发现里都遇不到；FromId/FromAssetId 查不到时按表解析。表由 tools/gen_league_facts.py
// 按卡表生成——硬币与 GAME_005 文本一致、皮肤技能与所在职业正主技能文本一致、皮肤英雄按职业归属；
// 功能变体不进表（JAIL_504t 三枚阵营硬币、变形/升级类皮肤技能），ReplaceCoin 照旧。
// 正主缺失、别名遮住注册表已有的卡、别名重复，装载时抛错。
// 一组断言：硬币同一对象、0 费、按别名打出加 1 临时法力；皮肤英雄与技能同一对象；全表逐一解析到正主；
// 注册表和 All 里没有别名；没进表的还是查不到；冒烟。
internal static class CardAliasProof
{
    [GroupProof("card-aliases")]
    internal static void Run()
    {
        Coin();
        SkinHeroAndPower();
        EveryEntryResolves();
        RegistryHasNoAliases();
        LeftOutStaysOut();
        Smoke();
    }

    private static void Coin()
    {
        var canonical = Cards.FromId("GAME_005");
        Check(canonical != null && canonical.Implemented && canonical.Cost == 0 && canonical.Type == CardType.SPELL,
            "the canonical coin GAME_005 is an implemented 0-cost spell");
        Check(ReferenceEquals(Cards.FromId("BAR_COIN1"), canonical),
            "the Barrens coin resolves to the same card object as GAME_005");
        var entry = CardAliases.Entries.Single(e => e.Id == "BAR_COIN1");
        Check(ReferenceEquals(Cards.FromAssetId(entry.Dbf), canonical),
            "the Barrens coin's dbf also resolves to GAME_005");
    }

    private static void SkinHeroAndPower()
    {
        Check(ReferenceEquals(Cards.FromId("HERO_06as"), Cards.FromId("HERO_06")),
            "the Lunara skin hero resolves to the base druid hero");
        // 皮肤技能的正主由引擎自己的 FromAssetId 按 dbf 解析——对局里给英雄装技能走的就是这条路,
        // 所以解析出来必须正是引擎会装给这个职业基础英雄的那一张。
        var druidPower = Cards.FromAssetId(Cards.FromId("HERO_06")[GameTag.HERO_POWER]);
        Check(druidPower != null && druidPower.Type == CardType.HERO_POWER,
            "the engine resolves the druid hero's power from the hero's tag");
        var druid = CardAliases.Entries.FirstOrDefault(e => e.Id == "HERO_06ashp");
        if (druid == null)
            Check(Cards.FromId("HERO_06ashp") == null, "an unaliased skin power still resolves to nothing");
        else
            Check(druid.CanonicalDbf != 0 && ReferenceEquals(Cards.FromId("HERO_06ashp"), druidPower)
                && ReferenceEquals(Cards.FromAssetId(druid.CanonicalDbf), druidPower),
                "the druid skin power resolves to the power the engine installs for the class");
        var priest = CardAliases.Entries.FirstOrDefault(e => e.Id == "CS1h_001_H1");
        Check(priest != null && priest.CanonicalDbf != 0
            && ReferenceEquals(Cards.FromId("CS1h_001_H1"), Cards.FromAssetId(priest.CanonicalDbf))
            && ReferenceEquals(Cards.FromId("CS1h_001_H1"), Cards.FromId("CS1h_001")),
            "the priest skin power variant resolves to Lesser Heal, the card the engine installs");
    }

    private static void EveryEntryResolves()
    {
        Check(CardAliases.Entries.Length > 0, "the alias document was loaded: " + CardAliases.Entries.Length + " aliases");
        Check(CardAliases.Entries.Select(e => e.Id).Distinct().Count() == CardAliases.Entries.Length,
            "no alias id is listed twice");
        var aliasIds = CardAliases.Entries.Select(e => e.Id).ToHashSet(StringComparer.Ordinal);
        var failures = CardAliases.Entries.Where(e =>
        {
            // 和装载器同一套解析: canonicalDbf 给了就按引擎的 FromAssetId 解析, 字符串只是留档。
            var canonical = e.CanonicalDbf != 0 ? Cards.FromAssetId(e.CanonicalDbf) : Cards.FromId(e.Canonical);
            return canonical == null
                || !ReferenceEquals(Cards.FromId(e.Id), canonical)
                || !ReferenceEquals(Cards.FromAssetId(e.Dbf), canonical)
                || e.CanonicalDbf == 0 && aliasIds.Contains(e.Canonical);
        }).ToList();
        Check(failures.Count == 0,
            "every alias resolves to its canonical by id and dbf, and no canonical is itself an alias"
            + (failures.Count == 0 ? "" : "; failing: " + string.Join(", ", failures.Select(f => f.Id + "->" + f.Canonical))));
    }

    private static void RegistryHasNoAliases()
    {
        var inRegistry = CardAliases.Entries.Where(e => Cards.All.Any(c => c.Id == e.Id)).Select(e => e.Id).ToList();
        Check(inRegistry.Count == 0, "no alias id remains in the card registry" + (inRegistry.Count == 0 ? "" : "; found: " + string.Join(", ", inRegistry.Take(8))));
    }

    private static void LeftOutStaysOut()
    {
        // 奇利亚斯的画框折叠是模拟器侧的活(ReplayCapture.Cosmetic → TOY_330t5): 2026-12-19 起八个画法框
        // TOY_330t5..t12 都进了 tokens.txt（真实对局里组装体的实体 id 就是画法框，重演器按记录拟合模块对）。
        // 没进表的框（卡表里有行、引擎的 ZilliaxArt 集不认的 TOY_330t26）在引擎里照旧没有。
        Check(Cards.FromId("TOY_330t26") == null,
            "a cosmetic frame that is not in the alias table still resolves to nothing");
        var jail = Cards.FromId("JAIL_504t");
        Check(jail != null && !ReferenceEquals(jail, Cards.FromId("GAME_005")),
            "a functional coin (the Jade Coin does more than GAME_005) stays its own card");
    }

    private static void Smoke()
    {
        var game = MechanicProof.NewGame();
        var player = game.Player1;
        MechanicProof.SetHand(player, "BAR_COIN1");
        game.DeathProcessingAndAuraUpdate();
        // 归一后实体的卡牌就是正主 GAME_005, 手里按正主 ID 找它。
        Check(MechanicProof.InHand(player, "GAME_005") != null, "the coin planted by its printing sits in the hand as GAME_005");
        MechanicProof.Mana(player, 1);
        Check(player.RemainingMana == 1, "the player has 1 mana before the coin");
        MechanicProof.Play(player, MechanicProof.InHand(player, "GAME_005"));
        Check(player.RemainingMana == 2, "playing the coin by its alias id gives the +1 temp mana: " + player.RemainingMana);
    }

    private static void Check(bool condition, string message) => MechanicProof.Check(condition, message);
}
