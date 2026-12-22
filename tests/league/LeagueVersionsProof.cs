using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using SabberStoneCore.CardSets.Client;
using SabberStoneCore.CardSets.Client.Sets.League;
using SabberStoneCore.Loader;
using SabberStoneCore.Model;

// 单卡文件（[LeagueCard]）的版本指纹和卡表对得上。卡表改了卡，指纹就对不上：编译来的重跑 tools/league/cardgen，
// 手写的照新的文本改行为、改 Version。一次把过期的全列出来。注册行自己的身份证也在这一组核：(ID, dbfId) 对
// 要和卡表里该 ID 的行一致。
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
            Card card = Cards.FromId(id);
            if (version == null)
            {
                // 基础定义卡：没有卡表行、没有指纹可钉；有卡表行的卡（wild.json 行或基文件里刷新过的行）
                // FactsVersion 不为空，说明它必须带 Version。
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

        // 注册行的身份证：每个 [LeagueCard] 的 (ID, dbfId) 对要和卡表里该 ID 的行一致（Cards.FromId(ID) 存在，
        // Card.AssetId 就是卡表 dbfId）。末日仪式（CS3_002，dbf 89144）的行为曾顶着内部 id Story_09_RitualofDoom
        // （dbf 75921）注册——那一对和卡表自相一致，装载不炸、对局照跑，两周后才被采样词表闸揪出来；指纹那一层
        // 也拦不住它（FactsVersion 对的是同一张错行卡）。LeagueVersions 只有 ID 和指纹，dbfId 只在特性上：
        // 反射按 Apply 的同一条扫描取行，独立核一遍，错对在这里点名（文件 ID、注册 dbfId、卡表 dbfId）。
        var rows = typeof(LeagueCardAttribute).Assembly.GetTypes()
            .SelectMany(type => type.GetMethods(BindingFlags.Static | BindingFlags.Instance
                | BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.DeclaredOnly))
            .SelectMany(method => method.GetCustomAttributes<LeagueCardAttribute>()
                .Select(spec => (Spec: spec, Method: method)))
            .OrderBy(entry => entry.Spec.Id, StringComparer.Ordinal).ToArray();
        Proof.Check(rows.Length == EffectModules.LeagueVersions.Count,
            "the reflection scan sees exactly the rows the registry holds"
            + $" ({rows.Length} [LeagueCard] rows, {EffectModules.LeagueVersions.Count} registered)");
        var identity = new List<string>();
        foreach (var (spec, method) in rows)
        {
            Card card = Cards.FromId(spec.Id);
            if (card == null)
                identity.Add($"{spec.Id} (registered dbfId {spec.DbfId}, card table has no row; file {method.DeclaringType?.Name})");
            else if (card.AssetId != spec.DbfId)
                identity.Add($"{spec.Id} (registered dbfId {spec.DbfId}, card table dbfId {card.AssetId}; file {method.DeclaringType?.Name})");
        }
        Proof.Check(identity.Count == 0, identity.Count + " league card registrations name a card-table row their dbfId does not match:"
            + " " + string.Join(", ", identity));

        Console.WriteLine($"PASS league versions: {EffectModules.LeagueVersions.Count - baseRows} card files match the card table, {baseRows} base-row card files carry no card-table row,"
            + $" and all {rows.Length} registrations' (id, dbfId) pairs name their own card-table row");
    }
}
