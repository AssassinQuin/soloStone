using System;
using System.Collections.Generic;
using System.Linq;
using SabberStoneCore.Kettle;
using SabberStoneCore.Loader;
using SabberStoneCore.Model;

// Kettle 视觉层三份目录（deck-spawn-play-spells / require-public-origin / visual-timer-pairs）的转录闸：
// 行数、逐 id 过卡表、关键成员抽查，再加 IsDeckSpawnPlaySpell 读点的端到端确认；转录错误在这里爆，不在重演里静默错。
// 检查信息用英文：有些 Windows 终端会把中文输出显示成乱码。
internal static class KettleVisualCatalogsProof
{
    [GroupProof("kettle-catalogs")]
    internal static void Run()
    {
        // deck-spawn 施法名单：根数组（PowerHistory.DeckSpawnPlaySpells 的装载源），成员判断无序，不得有重复。
        var deckSpawn = Catalogs.IdArray("deck-spawn-play-spells");
        Proof.Check(deckSpawn.Count == 26, $"deck-spawn-play-spells has {deckSpawn.Count} ids, expected 26");
        Proof.Check(deckSpawn.Distinct().Count() == deckSpawn.Count, "deck-spawn-play-spells carries duplicate ids");
        foreach (string id in deckSpawn)
            Proof.Check(Cards.FromId(id) != null, "deck-spawn-play-spells id is not in the card table: " + id);
        var deckSpawnSet = new HashSet<string>(deckSpawn, StringComparer.Ordinal);
        foreach (string key in new[] { "AT_035", "LOE_019t", "JAIL_882", "UNG_851" })
            Proof.Check(deckSpawnSet.Contains(key), "deck-spawn-play-spells is missing " + key);
        Proof.Check(!deckSpawnSet.Contains("CS2_029"), "deck-spawn-play-spells must not carry the dummy CS2_029");

        // 读点端到端：静态字段随 PowerHistory 首次使用装载，名单里的卡命中，名单外与 null 不命中。
        Proof.Check(PowerHistory.IsDeckSpawnPlaySpell("AT_035"), "IsDeckSpawnPlaySpell(AT_035) should be true");
        Proof.Check(!PowerHistory.IsDeckSpawnPlaySpell("CS2_029"), "IsDeckSpawnPlaySpell(CS2_029) should be false");
        Proof.Check(!PowerHistory.IsDeckSpawnPlaySpell(null), "IsDeckSpawnPlaySpell(null) should be false");

        // 公共起点法术名单：集合目录（requirePublicOrigin 的 id 或），DEATHRATTLE 判定留在引擎不进目录。
        var requirePublicOrigin = Catalogs.IdSet("require-public-origin");
        Proof.Check(requirePublicOrigin.Count == 6, $"require-public-origin has {requirePublicOrigin.Count} ids, expected 6");
        foreach (string id in requirePublicOrigin)
            Proof.Check(Cards.FromId(id) != null, "require-public-origin id is not in the card table: " + id);
        foreach (string key in new[] { "END_024", "FIR_902", "JAIL_881t", "JAIL_443t", "TIME_025t", "JAIL_319" })
            Proof.Check(requirePublicOrigin.Contains(key), "require-public-origin is missing " + key);

        // 视觉计时器对：卡→其计时器附魔（EDR_482 的伤害视觉借 EDR_482e 的配方），键值都要在卡表里。
        var timerPairs = Catalogs.StringMap("visual-timer-pairs");
        Proof.Check(timerPairs.Count == 1, $"visual-timer-pairs has {timerPairs.Count} pairs, expected 1");
        Proof.Check(timerPairs.TryGetValue("EDR_482", out var timer) && timer == "EDR_482e",
            "visual-timer-pairs should map EDR_482 to EDR_482e, got " + (timer ?? "nothing"));
        Proof.Check(Cards.FromId("EDR_482") != null && Cards.FromId(timer) != null,
            "visual-timer-pair ids must both be in the card table");

        Console.WriteLine("PASS kettle catalogs: deck-spawn-play-spells 26 ids, require-public-origin 6 ids, "
            + "visual-timer-pairs EDR_482->EDR_482e; every id is in the card table and IsDeckSpawnPlaySpell reads the catalog");
    }
}
