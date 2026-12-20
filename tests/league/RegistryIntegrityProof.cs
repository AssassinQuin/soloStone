using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using SabberStoneCore.CardSets.Client;
using SabberStoneCore.Enums;
using SabberStoneCore.Loader;
using SabberStoneCore.Model;

// 卡表和行为登记的唯一性。2026-12-11 的 DRG_056 坑（docs/PITFALLS.md）：空降歹徒在 Sets/DRG/DragonsCards.cs
// 和 LeagueCards.cs 各登记了一次，EffectModules 共用字典的第二次 Add 让 Cards 的类型初始化器抛异常，整个卡表起不来。
// 这里把那次事故变成全表性质：真实卡表和联赛登记里 ID、dbfId 都不重复；两个联赛定义文件的每一行恰好落在
// 一张注册卡上；[LeagueCard] 的文件和登记一一对应；再拿合成的重复证明检查和装载器守卫都抓得住重复。
// 检查信息用英文：有些 Windows 终端会把中文输出显示成乱码。
internal static class RegistryIntegrityProof
{
    [GroupProof("registry-integrity")]
    internal static void Run()
    {
        CardTableLoads();
        CardTableHasNoDuplicates();
        LeagueBehaviourRegistrations();
        LeagueFactRows();
        SyntheticDuplicatesAreDetected();
        Console.WriteLine($"PASS registry integrity: {Cards.Count} cards with unique ids and dbfIds, "
            + $"{EffectModules.ByDbfId.Count} behaviour modules, {EffectModules.LeagueByCardId.Count} corrected registrations, "
            + $"{EffectModules.LeagueVersions.Count} [LeagueCard] entries");
    }

    private static void CardTableLoads()
    {
        // 碰 Cards 才会触发静态构造（CardLoader → CardContainer → EffectModules.Apply/ApplyLeague）。
        // 重复注册在这里表现为 TypeInitializationException，内层才是 duplicate key；把内层也报出来。
        try
        {
            Proof.Check(Cards.Count > 0, "the card table loaded");
        }
        catch (Proof.Failure)
        {
            throw;
        }
        catch (Exception error)
        {
            Exception inner = error;
            while (inner.InnerException != null) inner = inner.InnerException;
            throw new Proof.Failure("the card table failed to load: " + error.Message
                + (ReferenceEquals(inner, error) ? "" : " (inner: " + inner.Message + ")"));
        }
    }

    // 重复检查的真实样本和合成样本共用这一个函数。
    private static (List<string> Ids, List<string> Dbfs) Duplicates(IEnumerable<(string Id, int Dbf)> rows)
    {
        var list = rows.ToList();
        var ids = list.GroupBy(row => row.Id, StringComparer.Ordinal)
            .Where(group => group.Count() > 1)
            .Select(group => group.Key + " x" + group.Count()).ToList();
        var dbfs = list.GroupBy(row => row.Dbf)
            .Where(group => group.Count() > 1)
            .Select(group => group.Key + " (" + string.Join("/", group.Select(row => row.Id)) + ")").ToList();
        return (ids, dbfs);
    }

    private static void CardTableHasNoDuplicates()
    {
        var rows = Cards.All.Select(card => (Id: card.Id, Dbf: card.AssetId)).ToList();
        var (ids, dbfs) = Duplicates(rows);
        Proof.Check(ids.Count == 0, "no card ID appears twice in the card table: " + string.Join(", ", ids.Take(8)));
        Proof.Check(dbfs.Count == 0, "no dbfId appears twice in the card table: " + string.Join(", ", dbfs.Take(8)));
        // 查表两侧都必须落回同一张卡；dbfId 重复时 FromAssetId 只会返回先遇到的那一张。
        var unresolved = rows.Where(row =>
        {
            Card byId = Cards.FromId(row.Id);
            return byId == null || byId.AssetId != row.Dbf || Cards.FromAssetId(row.Dbf)?.Id != row.Id;
        }).Select(row => row.Id).Take(8).ToList();
        Proof.Check(unresolved.Count == 0, "every card table row resolves back to itself by id and dbfId: "
            + string.Join(", ", unresolved));
    }

    private static void LeagueBehaviourRegistrations()
    {
        IReadOnlyDictionary<int, string> byDbf = EffectModules.ByDbfId;
        IReadOnlyCollection<string> corrected = EffectModules.LeagueByCardId;
        var versions = EffectModules.LeagueVersions;
        Proof.Check(byDbf.Count > 0 && corrected.Count > 0 && versions.Count > 0,
            "the league behaviour registries are built: "
            + $"{byDbf.Count} modules, {corrected.Count} corrected, {versions.Count} card files");

        // 每个模块登记必须落在同一张卡上：卡存在，卡上的 dbfId 就是键；一个卡牌 ID 最多挂一个模块。
        var mismatched = byDbf.Where(pair => Cards.FromId(pair.Value)?.AssetId != pair.Key)
            .Select(pair => pair.Key + "->" + pair.Value).Take(8).ToList();
        Proof.Check(mismatched.Count == 0, "every behaviour module maps a dbfId to the card that carries it: "
            + string.Join(", ", mismatched));
        var reusedId = byDbf.GroupBy(pair => pair.Value, StringComparer.Ordinal)
            .Where(group => group.Count() > 1).Select(group => group.Key).Take(8).ToList();
        Proof.Check(reusedId.Count == 0, "one card id has at most one behaviour module: " + string.Join(", ", reusedId));

        // 校正卡的 RegisterId 登记：ID 不重复，并且每张都真的有一份校正定义，身份和自有卡一致。
        var repeatedCorrected = corrected.GroupBy(id => id, StringComparer.Ordinal)
            .Where(group => group.Count() > 1).Select(group => group.Key).Take(8).ToList();
        Proof.Check(repeatedCorrected.Count == 0, "no corrected card is registered twice: " + string.Join(", ", repeatedCorrected));
        var orphanCorrected = corrected.Where(id =>
        {
            Card shipped = Cards.FromId(id);
            return !LeagueFacts.TryGetCorrected(id, out var card) || card.Id != id
                || shipped == null || card.AssetId != shipped.AssetId;
        }).Take(8).ToList();
        Proof.Check(orphanCorrected.Count == 0, "every corrected registration resolves to one corrected definition: "
            + string.Join(", ", orphanCorrected));

        // [LeagueCard] 文件：ID 和 dbfId 都不重复；每一条恰好有一个行为登记接住它
        // （校正卡在 RegisterId 里，其余在 EffectModules 的 dbfId 模块里）。
        var missingCard = new List<string>();
        var fileRows = new List<(string Id, int Dbf)>();
        foreach (var entry in versions)
        {
            Card card = LeagueFacts.TryGetCorrected(entry.Id, out var correctedCard) ? correctedCard : Cards.FromId(entry.Id);
            if (card == null) missingCard.Add(entry.Id);
            else fileRows.Add((entry.Id, card.AssetId));
        }
        Proof.Check(missingCard.Count == 0, "every [LeagueCard] file resolves to a card definition: "
            + string.Join(", ", missingCard.Take(8)));
        var (fileIds, fileDbfs) = Duplicates(fileRows);
        Proof.Check(fileIds.Count == 0 && fileDbfs.Count == 0,
            "no [LeagueCard] entry repeats an id or dbfId: " + string.Join(", ", fileIds.Concat(fileDbfs).Take(8)));
        var wronglyRegistered = versions.Select(entry => entry.Id).Where(id =>
        {
            bool correctedCard = LeagueFacts.TryGetCorrected(id, out _);
            bool byCorrected = corrected.Contains(id);
            Card card = Cards.FromId(id);
            bool byModule = card != null && byDbf.TryGetValue(card.AssetId, out string moduleId) && moduleId == id;
            return correctedCard ? !byCorrected : byCorrected || !byModule;
        }).Take(8).ToList();
        Proof.Check(wronglyRegistered.Count == 0,
            "each [LeagueCard] is registered exactly once, on its corrected definition when corrected and by dbfId otherwise: "
            + string.Join(", ", wronglyRegistered));
    }

    private static void LeagueFactRows()
    {
        var additions = LeagueFacts.Cards.Overlay.Cards;
        var patches = LeagueFacts.Patch.Overlay.Cards;
        Proof.Check(additions.Length > 0 && patches.Length > 0, "the league definition files are loaded");

        var addRows = additions.Select(d => (Id: d.CardId, Dbf: d.DbfId)).ToList();
        var patchRows = patches.Select(d => (Id: d.CardId, Dbf: d.DbfId)).ToList();
        var (addIds, addDbfs) = Duplicates(addRows);
        var (patchIds, patchDbfs) = Duplicates(patchRows);
        Proof.Check(addIds.Count == 0 && addDbfs.Count == 0,
            "wild.json has no duplicate card ID or dbfId: " + string.Join(", ", addIds.Concat(addDbfs).Take(8)));
        Proof.Check(patchIds.Count == 0 && patchDbfs.Count == 0,
            "wild-patch.json has no duplicate card ID or dbfId: " + string.Join(", ", patchIds.Concat(patchDbfs).Take(8)));

        // 同一张卡不能既是联赛新卡又是校正卡（两个文件各占一行）。
        var addIdSet = additions.Select(d => d.CardId).ToHashSet(StringComparer.Ordinal);
        var addDbfSet = additions.Select(d => d.DbfId).ToHashSet();
        var both = patches.Where(p => addIdSet.Contains(p.CardId) || addDbfSet.Contains(p.DbfId))
            .Select(p => p.CardId).Take(8).ToList();
        Proof.Check(both.Count == 0, "no card is both a league addition and a correction: " + string.Join(", ", both));

        IReadOnlyDictionary<int, string> byDbf = EffectModules.ByDbfId;
        IReadOnlyCollection<string> corrected = EffectModules.LeagueByCardId;

        // 每个新卡行恰好对应注册表里的一张卡；它的行为登记（如有）只能走 dbfId 模块那一条，且登记回的 ID 是它自己。
        // 「有行为当且仅当登记过」由 league-facts 钉着；这里补的是整表一一对应和两条登记渠道互不串。
        var badAdditions = new List<string>();
        foreach (var definition in additions)
        {
            Card card = Cards.FromId(definition.CardId);
            if (card == null || card.AssetId != definition.DbfId || !LeagueFacts.IsLeagueAdded(definition.CardId))
                badAdditions.Add(definition.CardId + " (registry)");
            else if (byDbf.TryGetValue(definition.DbfId, out string moduleId) && moduleId != definition.CardId)
                badAdditions.Add(definition.CardId + " (module " + moduleId + ")");
            else if (corrected.Contains(definition.CardId))
                badAdditions.Add(definition.CardId + " (corrected behaviour on an added card)");
        }
        Proof.Check(badAdditions.Count == 0,
            "every wild.json row maps to one registry card and at most one module registration: "
            + string.Join(", ", badAdditions.Take(8)));

        // 每个校正行绑定到同 ID、同 dbfId 的自带卡，校正版只建一份。
        var badPatches = new List<string>();
        foreach (var definition in patches)
        {
            Card shipped = Cards.FromId(definition.CardId);
            if (shipped == null || shipped.AssetId != definition.DbfId
                || !LeagueFacts.TryGetCorrected(definition.CardId, out Card correctedCard)
                || correctedCard.Id != definition.CardId || correctedCard.AssetId != definition.DbfId)
                badPatches.Add(definition.CardId);
        }
        Proof.Check(badPatches.Count == 0,
            "every wild-patch.json row binds one correction to the shipped card with the same id and dbfId: "
            + string.Join(", ", badPatches.Take(8)));
    }

    private static ClientOverlay.Document Overlay(params ClientOverlay.Definition[] cards) => new ClientOverlay.Document {
        SchemaVersion = 1, SourceBuild = "37.0.0.254477", ExportSha256 = new string('0', 64), Cards = cards,
    };

    private static void Rejects<T>(Action action, string message) where T : Exception
    {
        try
        {
            action();
        }
        catch (T)
        {
            return;
        }
        catch (Exception error)
        {
            throw new Proof.Failure(message + " (threw " + error.GetType().Name + ": " + error.Message + ")");
        }
        throw new Proof.Failure(message + " (no exception thrown)");
    }

    private static void SyntheticDuplicatesAreDetected()
    {
        // 数据层面的重复检查：拿 2026-12-11 事故的那张空降歹徒（DRG_056）造三种重复，必须都被抓出来。
        Card brigand = Cards.FromId("DRG_056");
        Proof.Check(brigand != null, "the card of the 2026-12-11 duplicate-registration incident (DRG_056) is in the card table");
        var row = (Id: brigand.Id, Dbf: brigand.AssetId);
        var (ids, dbfs) = Duplicates(new[] { row, row });
        Proof.Check(ids.Count == 1 && dbfs.Count == 1, "the duplicate finder catches the same id and dbfId listed twice");
        (ids, dbfs) = Duplicates(new[] { row, (row.Id, row.Dbf + 1) });
        Proof.Check(ids.Count == 1 && dbfs.Count == 0, "the duplicate finder catches a repeated card id under another dbfId");
        (ids, dbfs) = Duplicates(new[] { row, (row.Id + "_probe", row.Dbf) });
        Proof.Check(ids.Count == 0 && dbfs.Count == 1, "the duplicate finder catches a shared dbfId under another card id");

        // 装载器的真实守卫：叠加层和联赛定义遇到重复 ID / dbfId 都抛 InvalidDataException，不会悄悄覆盖。
        var probe = new ClientOverlay.Definition {
            CardId = "__registry_integrity_probe__", DbfId = 999999999, Name = "Probe", Text = "",
            Tags = new Dictionary<string, int> { ["202"] = (int)CardType.MINION, ["183"] = 1, ["321"] = 1 },
            ReferencedTags = new Dictionary<string, int>(),
        };
        var sameId = new ClientOverlay.Definition {
            CardId = probe.CardId, DbfId = probe.DbfId + 1, Name = "Probe", Text = "",
            Tags = probe.Tags, ReferencedTags = probe.ReferencedTags,
        };
        var sameDbf = new ClientOverlay.Definition {
            CardId = probe.CardId + "_2", DbfId = probe.DbfId, Name = "Probe", Text = "",
            Tags = probe.Tags, ReferencedTags = probe.ReferencedTags,
        };
        Rejects<InvalidDataException>(() => ClientOverlay.AddTo(Array.Empty<Card>(), Overlay(probe, sameId)),
            "the client overlay rejects a duplicate card ID");
        Rejects<InvalidDataException>(() => ClientOverlay.AddTo(Array.Empty<Card>(), Overlay(probe, sameDbf)),
            "the client overlay rejects a duplicate dbfId");

        // 联赛定义文件：同 ID 和同 dbfId 都按碰撞拒绝。LeagueFacts.AddTo 在第一条冲突就抛，不会改 LeagueAddedIds。
        var firstAddition = LeagueFacts.Cards.Overlay.Cards[0];
        var idProbe = new Card(firstAddition.CardId, 987654321, Array.Empty<Tag>(), new Dictionary<PlayReq, int>(),
            Array.Empty<string>(), Array.Empty<Tag>());
        Rejects<InvalidDataException>(() => LeagueFacts.AddTo(new[] { idProbe }),
            "league facts reject a duplicate card ID");
        var dbfProbe = new Card("__registry_integrity_dbf_probe__", firstAddition.DbfId, Array.Empty<Tag>(),
            new Dictionary<PlayReq, int>(), Array.Empty<string>(), Array.Empty<Tag>());
        Rejects<InvalidDataException>(() => LeagueFacts.AddTo(new[] { dbfProbe }),
            "league facts reject a duplicate dbfId");
    }
}
