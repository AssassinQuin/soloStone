using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json;

// facts/league/catalogs/ 的常备目录（策划表）闸：每个目录的每个 id 都必须在卡表里、行数符合预期。
// 策划表从引擎搬到 facts 之后的转录错误（错 id、漏行、重复）在这里爆，而不是在游戏里静默错。
internal static class CatalogsProof
{
    [GroupProof("catalogs")]
    internal static void Run()
    {
        if (!SabberStoneCore.Loader.Catalogs.TryGet("fabled-bundles", out var fabled))
            throw new InvalidOperationException("catalogs: fabled-bundles is missing from facts/league/catalogs/.");
        int rows = 0, companions = 0;
        var seen = new HashSet<string>(StringComparer.Ordinal);
        foreach (var row in fabled.EnumerateObject())
        {
            rows++;
            if (!seen.Add(row.Name)) throw new InvalidOperationException("catalogs: duplicate fabled row " + row.Name);
            SabberStoneCore.Model.Cards.FromId(row.Name);
            foreach (var companion in row.Value.EnumerateArray())
            {
                companions++;
                string id = companion.GetString();
                if (!seen.Add(id)) throw new InvalidOperationException("catalogs: duplicate fabled id " + id);
                if (SabberStoneCore.Model.Cards.FromId(id) == null)
                    throw new InvalidOperationException("catalogs: fabled id is not in the card table: " + id);
            }
        }
        if (rows != 11 || companions != 29)
            throw new InvalidOperationException(
                $"catalogs: fabled-bundles has {rows} rows / {companions} companions, expected 11 / 29.");

        // 简单清点目录：{"键": [id, …]} 或 {"键": 数}，每个 id 都要在卡表里。形状来自各迁移批的报告。
        void CountIds(string name, int expectedKeys, int expectedIds, bool keyIsCardId = true)
        {
            if (!SabberStoneCore.Loader.Catalogs.TryGet(name, out var catalog))
                throw new InvalidOperationException("catalogs: " + name + " is missing from facts/league/catalogs/.");
            int keys = 0, ids = 0;
            var localSeen = new HashSet<string>(StringComparer.Ordinal);
            foreach (var entry in catalog.EnumerateObject())
            {
                keys++;
                if (!localSeen.Add(entry.Name)) throw new InvalidOperationException("catalogs: duplicate key " + name + "/" + entry.Name);
                if (entry.Value.ValueKind == JsonValueKind.Array)
                {
                    if (entry.Value.GetArrayLength() == 0) ids++; // 空数组＝集合目录，键本身就是卡牌 id。

                    foreach (var cell in entry.Value.EnumerateArray())
                    {
                        string id = cell.GetString();
                        ids++;
                        if (!localSeen.Add(entry.Name + "/" + id)) throw new InvalidOperationException("catalogs: duplicate id " + name + "/" + id);
                        if (SabberStoneCore.Model.Cards.FromId(id) == null)
                            throw new InvalidOperationException("catalogs: " + name + " id is not in the card table: " + id);
                    }
                }
                else ids++; // 值是单个数字（如 assemble 之外的 id→dbf 映射），键就是卡牌 id。
                if (keyIsCardId && SabberStoneCore.Model.Cards.FromId(entry.Name) == null)
                    throw new InvalidOperationException("catalogs: " + name + " key is not in the card table: " + entry.Name);
            }
            if (keys != expectedKeys || ids != expectedIds)
                throw new InvalidOperationException(
                    $"catalogs: {name} has {keys} keys / {ids} ids, expected {expectedKeys} / {expectedIds}.");
        }

        CountIds("zilliax-modules", 1, 8);          // TOY_330 的八个模块（DeckbuildingRules）
        CountIds("zilliax-art", 1, 8);              // TOY_330 的八个外观（原 Range(5,8)）
        CountIds("companion-roster", 1, 3, keyIsCardId: false); // 默认随伴名单 NEW1_032/033/034（CompanionRules；键是 "default"）
        CountIds("entity-reference-cards", 13, 13); // PayloadRules 的实体引用卡（id→DBF builder 类型）
        CountIds("reference-tag-cards", 7, 7);      // PayloadRules 的引用标签卡
        CountIds("masked-entity-builder-cards", 16, 16); // PayloadRules 的遮蔽实体构建卡
        CountIds("classic-hero-powers", 9, 18);     // 经典模式英雄技能对（原 HeroPowers/Upgrades 平行数组，键=vanilla 英雄卡）
        CountIds("classic-base-ids", 5, 5, keyIsCardId: false); // 经典模式变体→宿主卡别名（原 BaseId switch 五对；键是谜题/衍生 token）

        // dark-gifts：噩梦礼物注册表（原 DarkGifts.Registry，10 行数组），形状 [{SpellId, SpellDbfId,
        // EnchantmentId, EnchantmentDbfId}]。行序即抽样序（Open/Give 按下标随机取），数组必须保序；
        // 原表就没有 EDR_100t4（t3 直接跳 t5），按原文照录，不是漏行。
        if (!SabberStoneCore.Loader.Catalogs.TryGet("dark-gifts", out var gifts))
            throw new InvalidOperationException("catalogs: dark-gifts is missing from facts/league/catalogs/.");
        var giftSpells = new HashSet<string>(StringComparer.Ordinal);
        int giftRows = 0;
        foreach (var gift in gifts.EnumerateArray())
        {
            giftRows++;
            string spell = gift.GetProperty("SpellId").GetString();
            string enchant = gift.GetProperty("EnchantmentId").GetString();
            if (!giftSpells.Add(spell)) throw new InvalidOperationException("catalogs: duplicate dark-gifts spell " + spell);
            if (SabberStoneCore.Model.Cards.FromId(spell) == null || SabberStoneCore.Model.Cards.FromId(enchant) == null)
                throw new InvalidOperationException("catalogs: dark-gifts id is not in the card table: " + spell + " / " + enchant);
        }
        if (giftRows != 10 || gifts.EnumerateArray().First().GetProperty("SpellId").GetString() != "EDR_100t"
            || gifts.EnumerateArray().Last().GetProperty("SpellId").GetString() != "EDR_100t13"
            || gifts.EnumerateArray().First().GetProperty("EnchantmentDbfId").GetInt32() != 113803)
            throw new InvalidOperationException(
                $"catalogs: dark-gifts has {giftRows} rows or wrong ordering, expected 10 rows EDR_100t..EDR_100t13.");

        // assemble：钉死的 tag-4533 身份表（原 AssembleCatalog.Entries，321 行），形状 {"ID": [dbfId, 文本]}。
        // 表按客户端导出（37.0.0.254477）全量转录，其中 31 个 id 卡表还没收录（未实现的卡）；
        // 这份清单是静态核对事实表得来的：某个 id 一旦被卡表收录，或新 id 掉进表里，都要人工核对后改这里。
        var assembleExpectedMissing = new HashSet<string>(StringComparer.Ordinal) {
            "AV_337", "BAR_310", "BAR_313", "BAR_551", "BAR_878", "BT_014", "BT_321", "BT_351", "BT_416",
            "BT_480", "BT_493", "BT_510", "CORE_BAR_551", "CORE_OG_330", "DMF_067", "NX2_028", "ONY_022",
            "REV_308", "RLK_066", "RLK_083", "RLK_121", "RLK_657", "RLK_814", "SW_047", "TTN_843", "TTN_866",
            "TTN_907", "WON_096", "WW_329", "YOD_026", "YOP_034"
        };
        if (!SabberStoneCore.Loader.Catalogs.TryGet("assemble", out var assemble))
            throw new InvalidOperationException("catalogs: assemble is missing from facts/league/catalogs/.");
        int assembleRows = 0;
        var assembleSeen = new HashSet<string>(StringComparer.Ordinal);
        var assembleMissing = new HashSet<string>(StringComparer.Ordinal);
        foreach (var row in assemble.EnumerateObject())
        {
            assembleRows++;
            if (!assembleSeen.Add(row.Name)) throw new InvalidOperationException("catalogs: duplicate assemble row " + row.Name);
            // FromId 对查不到的 id 返回 null（别名兜底也查不到就是没收录），不许吞掉：必须落进预期缺失清单。
            var card = SabberStoneCore.Model.Cards.FromId(row.Name);
            if (card == null)
            {
                if (!assembleExpectedMissing.Contains(row.Name))
                    throw new InvalidOperationException("catalogs: assemble id is neither in the card table nor in the expected-missing list: " + row.Name);
                assembleMissing.Add(row.Name);
                continue;
            }
            if (assembleExpectedMissing.Contains(row.Name))
                throw new InvalidOperationException("catalogs: assemble id was expected missing from the card table but is registered now; reconcile the list: " + row.Name);
            if (card.AssetId != row.Value[0].GetInt32())
                throw new InvalidOperationException(
                    $"catalogs: assemble row {row.Name} pins dbfId {row.Value[0].GetInt32()}, card table says {card.AssetId}.");
        }
        if (assembleRows != 321)
            throw new InvalidOperationException($"catalogs: assemble has {assembleRows} rows, expected 321.");
        if (!assembleMissing.SetEquals(assembleExpectedMissing))
            throw new InvalidOperationException(
                "catalogs: expected-missing assemble ids not present in the file anymore: " + string.Join(", ", assembleExpectedMissing.Except(assembleMissing)));
        // 抽查 3 行（原 C# 表的首、中、末行）；转录错误（错 dbfId、错文本）在这里爆。
        (string Id, int DbfId, string Text)[] sampled = {
            ("AV_337", 70245, "[x]<b>Taunt</b>\n<b>Deathrattle:</b>& Summon two\n2/4 Cubs with <b>Taunt</b>."),
            ("EDR_492", 115365, "<b>Battlecry:</b>& Summon three 1/1 Ducklings with <b>Rush</b>."),
            ("YOP_034", 61972, "[x]At the end of your turn,&\ndeal 10 damage to a\nrandom enemy minion.")
        };
        foreach (var (id, dbfId, text) in sampled)
        {
            if (!assemble.TryGetProperty(id, out var cells) || cells.GetArrayLength() != 2
                || cells[0].GetInt32() != dbfId || cells[1].GetString() != text)
                throw new InvalidOperationException("catalogs: assemble row drifted from the source table: " + id);
        }
    }
}
