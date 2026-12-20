using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;
using LeagueSim;
using SabberStoneCore.Actions;
using SabberStoneCore.Config;
using SabberStoneCore.Enums;

// 池里牌表的隐形不变值（优化计划 2026-12-19，Task 5、10；设计 docs/superpowers/specs/2026-12-19-optimization-slimming-invariants-design.md
// 第 3.2 节 ⑦、⑫）：
// ⑦ 牌表的键无碰撞：data/league/wild-meta-*.json 的全部 versions（连同没有 deck_id 的版本）的 Key 两两不同，
//    都是 12 位小写十六进制；牌表代码再算一遍 DeckList.KeyOf(code)，要和存下来的键相同。
//    生日界：键是 SHA-1 前 12 位（48 位），n 副牌表的碰撞概率约 n²/2⁴⁹；约 209 副时约 4×10⁻¹⁰。
// ⑫ 牌表合法：池里每副带代码（code）的牌表过 DeckbuildingRules.Validate（complete: true），
//    主牌总数对（雷纳索尔 40 张、阿扎莉娜 20 张、其余 30 张），单卡不超过 MaxAllowedInDeck（传说 1、其余 2）。
//    近似原型没有牌表代码（也没有 versions），不是牌表，AllFromMetaFile 不取她们，不在这个证明里。
// 检查信息用英文：有些 Windows 终端会把中文输出显示成乱码。
internal static class DeckKeysProof
{
    private const string MetaFile = "data/league/wild-meta-2026-12.json";

    private static void Check(bool value, string message) => Proof.Check(value, message);

    private static string Describe(DeckList deck) => (deck.Id ?? deck.Key) + " (" + deck.Name + ")";

    [GroupProof("league-deck-keys")]
    internal static void Run()
    {
        KeysAreUnique();
        EveryCodedListIsValid();
        TruncatedCodesThrow();
        Console.WriteLine("PASS league deck keys: every deck list in the pool has a unique 12-hex key;"
            + " every coded deck list passes DeckbuildingRules.Validate and its deck-size and copy limits");
    }

    // ⑦ 穷举池里每副牌表（含没有 deck_id 的版本）：键互不相同、格式是 12 位小写十六进制、KeyOf(code) 对得上。
    private static void KeysAreUnique()
    {
        var decks = DeckList.AllFromMetaFile(DeckList.FindFile(MetaFile));
        Check(decks.Count > 0, "the meta file lists coded deck lists");
        var keys = decks.Select(deck => deck.Key).ToList();
        Check(keys.Distinct().Count() == keys.Count,
            $"deck keys collide: {decks.Count} lists, {keys.Distinct().Count()} distinct keys");

        var badFormat = new List<string>();
        var mismatched = new List<string>();
        foreach (DeckList deck in decks)
        {
            if (deck.Key == null || !Regex.IsMatch(deck.Key, "^[0-9a-f]{12}$"))
                badFormat.Add($"{Describe(deck)}: {deck.Key ?? "(null)"}");
            // AllFromMetaFile 只取带牌表代码的版本；键是代码的指纹，再算一遍必须和存下来的相同。
            if (!string.IsNullOrEmpty(deck.Code) && DeckList.KeyOf(deck.Code) != deck.Key)
                mismatched.Add($"{Describe(deck)}: stored {deck.Key}, KeyOf(code) {DeckList.KeyOf(deck.Code)}");
        }
        Check(badFormat.Count == 0, $"deck keys are 12 lowercase hex digits: {string.Join("; ", badFormat.Take(8))}");
        Check(mismatched.Count == 0, $"deck keys match KeyOf(code): {string.Join("; ", mismatched.Take(8))}");

        int withoutId = decks.Count(deck => deck.Id == null);
        Console.WriteLine($"  deck keys: {decks.Count} deck lists ({withoutId} without a deck_id), {keys.Distinct().Count()} distinct keys");
    }

    // ⑫ 穷举每副带代码的牌表：构筑规则（副牌组、双卡牌表等）不抛；主牌总数、单卡张数也在限额内。
    private static void EveryCodedListIsValid()
    {
        // 近似原型没有牌表代码（环境中她们也没有 versions），不是牌表；AllFromMetaFile 只取带 code 的版本，所以跳过。
        var decks = DeckList.AllFromMetaFile(DeckList.FindFile(MetaFile));
        var failures = new List<string>();
        int checkedCount = 0;
        foreach (DeckList deck in decks)
        {
            if (string.IsNullOrEmpty(deck.Code)) continue;   // 没有代码的版本不是牌表
            checkedCount++;
            string name = Describe(deck);
            try
            {
                // 卡牌 ID 清单（不是 dbf 号），带副牌组；complete: true 要求带副牌组选择的卡把选择填满。
                DeckbuildingRules.Validate(deck.Cards.Select(card => card.Id), deck.Sideboards,
                    FormatType.FT_WILD, complete: true, heroClass: deck.Hero.Class);
            }
            catch (InvalidOperationException error)
            {
                failures.Add($"{name}: Validate threw {error.Message}");
            }

            // 主牌总数：雷纳索尔（REV_018 / CORE_REV_018）40 张，阿扎莉娜（JAIL_430）20 张（她的牌表是 20 张加 20 张对手牌的复制），
            // 其余 30 张。DeckbuildingRules.Validate 不查 Wild 的牌组总数（注释写明「40-card deck size itself is not checked」），
            // 所以这里按现成的规矩数。
            bool renathal = deck.Cards.Any(card => card.Id == DeckbuildingRules.Renathal || card.Id == DeckbuildingRules.RenathalCore);
            bool azalina = deck.Cards.Any(card => card.Id == DeckbuildingRules.Azalina);
            int expected = renathal ? 40 : azalina ? 20 : 30;
            if (deck.Cards.Count != expected)
                failures.Add($"{name}: {deck.Cards.Count} main-deck cards, expected {expected}");

            // 单卡张数上限走引擎的 MaxAllowedInDeck：传说 1 张，其余 2 张。
            foreach (var copies in deck.Cards.GroupBy(card => card.Id))
            {
                int limit = copies.First().MaxAllowedInDeck;
                if (copies.Count() > limit)
                    failures.Add($"{name}: {copies.Key} appears {copies.Count()} times (limit {limit})");
            }
        }
        Check(checkedCount > 0, "the meta file lists coded deck lists");
        Check(failures.Count == 0,
            $"every coded deck list in the meta file is legal: {string.Join("; ", failures.Take(8))}");

        string sizes = string.Join(", ", decks.Where(deck => !string.IsNullOrEmpty(deck.Code))
            .GroupBy(deck => deck.Cards.Count).OrderBy(group => group.Key)
            .Select(group => $"{group.Key} cards x{group.Count()}"));
        Console.WriteLine($"  deck validity: {checkedCount} coded deck lists pass Validate; sizes: {sizes}");
    }

    // 截断的牌表代码必须抛 ArgumentException：否则边界检查放过读取尾部的空切片，残缺牌表会被静默解出来。
    // 合法的牌表代码仍要照常解出英雄和主牌张数。
    private static void TruncatedCodesThrow()
    {
        var decks = DeckList.AllFromMetaFile(DeckList.FindFile(MetaFile));
        Check(decks.Count > 0, "the meta file lists coded deck lists");
        var undecoded = new List<string>();
        foreach (DeckList deck in decks)
        {
            var decoded = DeckSerializer.Deserialize(deck.Code);
            if (decoded?.GetHero() == null || decoded.CardDbfIds.Values.Sum() != deck.Cards.Count)
                undecoded.Add(Describe(deck));
        }
        Check(undecoded.Count == 0, "every valid deck code still decodes: " + string.Join("; ", undecoded.Take(8)));

        // 用引擎自己序列化出的规范代码（尾部没有牌表里省略的多余段）测每一个前缀：
        // 少任何一字节都必须是 ArgumentException，不能静默解出残缺牌表。
        Deck sample = DeckSerializer.Deserialize(decks[0].Code);
        byte[] bytes = Convert.FromBase64String(DeckSerializer.Serialize(sample, false));
        var accepted = new List<string>();
        for (int keep = 1; keep < bytes.Length; keep++)
        {
            try
            {
                DeckSerializer.Deserialize(Convert.ToBase64String(bytes, 0, keep));
                accepted.Add($"{keep}/{bytes.Length} bytes");
            }
            catch (ArgumentException)
            {
                // 预期的结果：截断的牌表代码不完整。
            }
        }
        Check(accepted.Count == 0, "a truncated deck code throws ArgumentException: " + string.Join(", ", accepted.Take(8)));
    }
}
