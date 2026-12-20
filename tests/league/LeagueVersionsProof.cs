using System;
using System.Collections.Generic;
using System.Linq;
using SabberStoneCore.CardSets.Client;
using SabberStoneCore.Loader;
using SabberStoneCore.Model;

// 单卡文件（[LeagueCard]）的版本指纹和卡表对得上。补丁改了卡，指纹就对不上：编译来的重跑 tools/league/cardgen，
// 手写的照新的文本改行为、改 Version。一次把过期的全列出来。
internal static class LeagueVersionsProof
{
    [GroupProof("league-versions")]
    internal static void Run()
    {
        // 登记表是卡牌注册表第一次被用到时才建的。单独跑这一个 proof 时先把它建起来：不碰注册表，下面一条都不查，
        // 也报「通过」（2026-12-13，类 B 的塔维什那一轮看出来的）。
        Proof.Check(Cards.All.Any() && EffectModules.LeagueVersions.Count > 0,
            "the league card registry is built: " + EffectModules.LeagueVersions.Count + " card files registered");
        var stale = new List<string>();
        int baseRows = 0;
        foreach (var (id, version) in EffectModules.LeagueVersions.OrderBy(entry => entry.Id, StringComparer.Ordinal))
        {
            Card card = LeagueFacts.TryGetCorrected(id, out Card corrected) ? corrected : Cards.FromId(id);
            if (version == null)
            {
                // 基础定义卡：没有卡表行、没有指纹可钉；有卡表行的卡（新卡或校正卡）FactsVersion 不为空，说明它必须带 Version。
                baseRows++;
                if (card.FactsVersion != null)
                    stale.Add($"{id} (base-row registration on a card with a card-table row)");
            }
            else if (card.FactsVersion == null)
                stale.Add(id + " (no definition row)");
            else if (card.FactsVersion != version)
                stale.Add($"{id} (file {version}, card table {card.FactsVersion})");
        }
        Proof.Check(stale.Count == 0, stale.Count + " card files were written for another version of their card; rerun tools/league/cardgen for the compiled ones"
            + " and review the rest: " + string.Join(", ", stale));
        Console.WriteLine($"PASS league versions: {EffectModules.LeagueVersions.Count - baseRows} card files match the card table, {baseRows} base-row card files carry no card-table row");
    }
}
