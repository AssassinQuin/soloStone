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

        // 类→卡 id 的串值映射（值是卡牌 id，键是职业名，不是卡）：每个值都要在卡表里。
        void CountIdMap(string name, int expectedKeys)
        {
            if (!SabberStoneCore.Loader.Catalogs.TryGet(name, out var map))
                throw new InvalidOperationException("catalogs: " + name + " is missing from facts/league/catalogs/.");
            int keys = 0;
            foreach (var entry in map.EnumerateObject())
            {
                keys++;
                string id = entry.Value.GetString()
                    ?? throw new InvalidOperationException("catalogs: " + name + "/" + entry.Name + " value is not a string.");
                if (SabberStoneCore.Model.Cards.FromId(id) == null)
                    throw new InvalidOperationException("catalogs: " + name + " id is not in the card table: " + id);
            }
            if (keys != expectedKeys)
                throw new InvalidOperationException($"catalogs: {name} has {keys} keys, expected {expectedKeys}.");
        }
        CountIdMap("imbue-blessings", 8);           // 注能祝福（职业→注入技能，ImbueRules）
        CountIdMap("herald-soldiers", 6);           // 先驱士兵 token（职业→士兵，HeraldRules）
        CountIdMap("default-heroes", 11);           // 职业→默认英雄（原 Cards.HeroCard switch 十一位）
        CountIdMap("hero-power-assets", 11);        // 客户端 asset id→英雄技能卡（原 Cards.GetHeroPower switch）
        CountIdMap("asset-id-overrides", 2);        // asset 覆盖特判（原 Cards.FromAssetId 两处，命中先于索引）
        CountIdMap("healing-roles", 5);             // 治疗机制的角色牌（失血替换/治疗加成/治疗转伤害，HealingRules）
        CountIdMap("prepare-enchants", 3);          // 准备机制的附魔（折扣/回合标记/挂牌，PrepareRules）

        // copy-shapes：复制/变身时的卡牌行为标记（原 Copy.cs/TransformCopyTask 的 id 分支），键=附魔或卡 id，
        // 值是行为对象。VAN_ 变体行只存在于零售卡表，运行时卡表（基础文件）没有它们——它们在狂野联赛不会被
        // 生成，装载器也不做 FromId 校验，所以这里只数行数并抽查两张狂野可达的 id 真在卡表里。
        if (!SabberStoneCore.Loader.Catalogs.TryGet("copy-shapes", out var copyShapes))
            throw new InvalidOperationException("catalogs: copy-shapes is missing from facts/league/catalogs/.");
        int copyRows = 0;
        foreach (var shapeRow in copyShapes.EnumerateObject())
        {
            copyRows++;
            if (shapeRow.Value.ValueKind != JsonValueKind.Object || !shapeRow.Value.EnumerateObject().Any())
                throw new InvalidOperationException("catalogs: copy-shapes/" + shapeRow.Name + " has no behaviour cell.");
        }
        if (copyRows != 10)
            throw new InvalidOperationException($"catalogs: copy-shapes has {copyRows} rows, expected 10.");
        if (SabberStoneCore.Model.Cards.FromId("EDR_950") == null || SabberStoneCore.Model.Cards.FromId("DINO_417e") == null)
            throw new InvalidOperationException("catalogs: copy-shapes wild-reachable ids are not in the card table.");

        // card-table-removals：卡表剔除清单（原 Data.Cards.Remove 特例），根数组。
        if (!SabberStoneCore.Loader.Catalogs.TryGet("card-table-removals", out var removals))
            throw new InvalidOperationException("catalogs: card-table-removals is missing from facts/league/catalogs/.");
        if (removals.GetArrayLength() != 1 || removals[0].GetString() != "HERO_01c")
            throw new InvalidOperationException(
                $"catalogs: card-table-removals has {removals.GetArrayLength()} entries, expected exactly HERO_01c.");

        CountIds("unpredictable-cards", 22, 22);    // 随机变形名单（原 GameConfig.UnPredictableCardIDs，集合目录）
        CountIds("doppelgangster-trio", 3, 6);      // 分身三连体 {成员:[左,右]}（原 SpecificTask 三连体生成）

        // deathwing-discount：死亡之翼减费接收方（原 CostRules.DeathwingDiscount 的 case 清单，键=附魔
        // CATA_497e）。五个接收方现不在任何注册面（四个 CORE_ 变体加裸 CS3_036，事实源逐个核过，
        // 现状是死分支，照录原表）；一旦被卡表收录，要人工复核后从这里摘除豁免。
        if (!SabberStoneCore.Loader.Catalogs.TryGet("deathwing-discount", out var dwDiscount))
            throw new InvalidOperationException("catalogs: deathwing-discount is missing from facts/league/catalogs/.");
        var dwExpectedDead = new HashSet<string>(StringComparer.Ordinal)
            { "CS3_036", "CORE_NEW1_030", "CORE_OG_317", "CORE_CS3_036", "CORE_DRG_026" };
        int dwReceivers = 0;
        foreach (var receiver in dwDiscount.EnumerateObject())
        {
            foreach (var cell in receiver.Value.EnumerateArray())
            {
                dwReceivers++;
                string rid = cell.GetString();
                if (SabberStoneCore.Model.Cards.FromId(rid) == null && !dwExpectedDead.Contains(rid))
                    throw new InvalidOperationException("catalogs: deathwing-discount id is not in the card table: " + rid);
            }
        }
        if (dwReceivers != 9 || dwDiscount.EnumerateObject().Count() != 1)
            throw new InvalidOperationException(
                $"catalogs: deathwing-discount has {dwReceivers} receivers, expected 9 under one key.");

        // random-target-cards：随机目标名单（原 BasicHeroPowerRules.RandomTargetsActive），根数组，成员判断无序。
        if (!SabberStoneCore.Loader.Catalogs.TryGet("random-target-cards", out var randomTargets))
            throw new InvalidOperationException("catalogs: random-target-cards is missing from facts/league/catalogs/.");
        if (randomTargets.GetArrayLength() != 2)
            throw new InvalidOperationException($"catalogs: random-target-cards has {randomTargets.GetArrayLength()} entries, expected 2.");
        foreach (var target in randomTargets.EnumerateArray())
            if (SabberStoneCore.Model.Cards.FromId(target.GetString()) == null)
                throw new InvalidOperationException("catalogs: random-target-cards id is not in the card table: " + target.GetString());

        // zephrys-wishes：泽瑞斯许愿候选表（原 ZephrysPool.Build 的 152 行 Add）。行序＝同分决胜序
        // （ZephrysWish 按下标 ThenBy），必须保序；门名/枚举名的严格校验在装载器里（未知即抛），这里闸
        // 行数、首尾钉与卡表存在性。
        if (!SabberStoneCore.Loader.Catalogs.TryGet("zephrys-wishes", out var wishes))
            throw new InvalidOperationException("catalogs: zephrys-wishes is missing from facts/league/catalogs/.");
        int wishRows = 0;
        string firstWish = null, lastWish = null;
        foreach (var wish in wishes.EnumerateArray())
        {
            wishRows++;
            string wid = wish.GetProperty("id").GetString();
            if (firstWish == null) firstWish = wid;
            lastWish = wid;
            if (SabberStoneCore.Model.Cards.FromId(wid) == null)
                throw new InvalidOperationException("catalogs: zephrys-wishes id is not in the card table: " + wid);
        }
        if (wishRows != 152 || firstWish != "EX1_400" || lastWish != "EX1_189")
            throw new InvalidOperationException(
                $"catalogs: zephrys-wishes has {wishRows} rows ({firstWish}..{lastWish}), expected 152 rows EX1_400..EX1_189.");

        // sub-spell-recipes：表现层子法术配方（原 SubSpellRecipes 的 99 行 Add）。行序=文件序（查询按键
        // 进行，行序不影响播放）；同一张卡可以在多行出现（同卡多配方），不按重复拒绝。闸行数、槽总数
        // 与卡表存在性。
        if (!SabberStoneCore.Loader.Catalogs.TryGet("sub-spell-recipes", out var subSpells))
            throw new InvalidOperationException("catalogs: sub-spell-recipes is missing from facts/league/catalogs/.");
        int recipeRows = 0, recipeSlots = 0;
        foreach (var recipe in subSpells.EnumerateArray())
        {
            recipeRows++;
            foreach (var card in recipe.GetProperty("cards").EnumerateArray())
            {
                recipeSlots++;
                if (SabberStoneCore.Model.Cards.FromId(card.GetString()) == null)
                    throw new InvalidOperationException("catalogs: sub-spell-recipes id is not in the card table: " + card.GetString());
            }
        }
        if (recipeRows != 99 || recipeSlots != 185)
            throw new InvalidOperationException(
                $"catalogs: sub-spell-recipes has {recipeRows} rows / {recipeSlots} id slots, expected 99 / 185.");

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

        // discover-recipes：发现配方目录（Actions/DiscoverRecipeRules 的 kind 表）。键是语义 kind 不是卡 id。
        // 闸 kind 数、关键过滤格，以及目录键与规则文件枚举（DiscoverRecipeRules.Kinds）逐名一致——
        // 目录里没有规则不认的 kind、反之报错；每格枚举值的严格校验在 DiscoverRecipeRules 装载时。
        if (!SabberStoneCore.Loader.Catalogs.TryGet("discover-recipes", out var discoverRecipes))
            throw new InvalidOperationException("catalogs: discover-recipes is missing from facts/league/catalogs/.");
        var recipeKinds = new HashSet<string>(StringComparer.Ordinal);
        foreach (var kind in discoverRecipes.EnumerateObject())
        {
            recipeKinds.Add(kind.Name);
            if (kind.Value.ValueKind != JsonValueKind.Object)
                throw new InvalidOperationException("catalogs: discover-recipes kind is not an object: " + kind.Name);
        }
        if (recipeKinds.Count != 12)
            throw new InvalidOperationException($"catalogs: discover-recipes has {recipeKinds.Count} kinds, expected 12.");
        var ruleKinds = new HashSet<string>(SabberStoneCore.Actions.DiscoverRecipeRules.Kinds, StringComparer.Ordinal);
        var catalogOnly = new HashSet<string>(recipeKinds); catalogOnly.ExceptWith(ruleKinds);
        var ruleOnly = new HashSet<string>(ruleKinds); ruleOnly.ExceptWith(recipeKinds);
        if (catalogOnly.Count > 0 || ruleOnly.Count > 0)
            throw new InvalidOperationException(
                $"catalogs: discover-recipes and DiscoverRecipeRules.Kinds disagree; catalog-only [{string.Join(", ", catalogOnly)}], rule-only [{string.Join(", ", ruleOnly)}].");
        string CellOf(string kind, string cell) =>
            discoverRecipes.TryGetProperty(kind, out var spec) && spec.TryGetProperty(cell, out var value)
                ? value.GetString() : null;
        if (CellOf("spells", "type") != "SPELL" || CellOf("secrets", "keyword") != "SECRET"
            || CellOf("beasts", "race") != "BEAST" || CellOf("dragons", "race") != "DRAGON"
            || CellOf("demons", "race") != "DEMON" || CellOf("mechs", "race") != "MECHANICAL"
            || CellOf("weapons", "type") != "WEAPON"
            || CellOf("other-class-spells", "classMode") != "OtherClass"
            || CellOf("any-class-weapons", "classMode") != "Any"
            || CellOf("exact-cost-minions", "costParam") != "exact"
            || CellOf("cost-capped-spells", "costParam") != "max"
            || CellOf("deathrattle-minions", "keyword") != "DEATHRATTLE")
            throw new InvalidOperationException("catalogs: discover-recipes key cells drifted from the rule surface.");

        // enchant-grant-shapes：附魔判别的形状表（Enchantment.GetInstance 五臂 + FollowRules 的跟手授予面，
        // 原先 21 处 id 点名）。行 {id, shape, oneTurn?}；gift 附魔不进（IS_NIGHTMARE_BONUS tag 已是声明）。
        // 闸 id 数、卡表存在性、shape 词表与引擎枚举（FollowRules.GrantShape）双向一致、逐形状成员集、
        // DED_002e 的 oneTurn=false；读点抽查走真装载（ShapeOf/OneTurnFollow/IsGrantCard）。
        if (!SabberStoneCore.Loader.Catalogs.TryGet("enchant-grant-shapes", out var grantShapes))
            throw new InvalidOperationException("catalogs: enchant-grant-shapes is missing from facts/league/catalogs/.");
        var shapeIds = new HashSet<string>(StringComparer.Ordinal);
        var shapesInFile = new HashSet<string>(StringComparer.Ordinal);
        foreach (var row in grantShapes.EnumerateObject())
        {
            if (!shapeIds.Add(row.Name)) throw new InvalidOperationException("catalogs: duplicate enchant-grant-shapes row " + row.Name);
            if (SabberStoneCore.Model.Cards.FromId(row.Name) == null)
                throw new InvalidOperationException("catalogs: enchant-grant-shapes id is not in the card table: " + row.Name);
            if (row.Value.ValueKind != JsonValueKind.Object || !row.Value.TryGetProperty("shape", out var shapeCell))
                throw new InvalidOperationException("catalogs: enchant-grant-shapes row has no shape cell: " + row.Name);
            shapesInFile.Add(shapeCell.GetString());
        }
        if (shapeIds.Count != 11)
            throw new InvalidOperationException($"catalogs: enchant-grant-shapes has {shapeIds.Count} rows, expected 11.");
        // 枚举成员是 PascalCase 复合词，目录里是连字符名——映射关系由装载器的 switch 拥有，这里显式对照；
        // 成员数守卫保证新增枚举成员时必须同步这份对照与目录词表。
        if (Enum.GetNames(typeof(SabberStoneCore.Actions.FollowRules.GrantShape)).Length != 5)
            throw new InvalidOperationException("catalogs: FollowRules.GrantShape grew a member; update the shape-name map here.");
        var enumShapes = new HashSet<string>(new[] { "follow", "script-data", "card-state", "trigger-visual" }, StringComparer.Ordinal);
        if (!shapesInFile.SetEquals(enumShapes))
            throw new InvalidOperationException(
                "catalogs: enchant-grant-shapes shape vocabulary and FollowRules.GrantShape disagree; file [" + string.Join(", ", shapesInFile)
                + "], enum [" + string.Join(", ", enumShapes) + "].");
        var shapeOf = new Dictionary<string, string>(StringComparer.Ordinal);
        foreach (var row in grantShapes.EnumerateObject())
            shapeOf[row.Name] = row.Value.GetProperty("shape").GetString();
        void ExpectShape(string shape, params string[] ids)
        {
            foreach (string id in ids)
                if (shapeOf.GetValueOrDefault(id) != shape)
                    throw new InvalidOperationException(
                        $"catalogs: enchant-grant-shapes/{id} is '{shapeOf.GetValueOrDefault(id)}', expected '{shape}'.");
        }
        ExpectShape("follow", "CAP_002e", "CAP_101e", "CAP_402e", "CAP_802e1", "DED_002e");
        ExpectShape("script-data", "JAIL_907e", "JAIL_907e02", "CAP_407e");
        ExpectShape("card-state", "GBL_999e", "TLC_450e");
        ExpectShape("trigger-visual", "EDR_469e");
        if (grantShapes.TryGetProperty("DED_002e", out var ded002e) && ded002e.TryGetProperty("oneTurn", out var dedOneTurn)
            && dedOneTurn.GetBoolean())
            throw new InvalidOperationException("catalogs: enchant-grant-shapes/DED_002e must carry oneTurn=false.");
        var followShape = SabberStoneCore.Actions.FollowRules.GrantShape.Follow;
        foreach (string id in new[] { "CAP_002e", "CAP_101e", "CAP_402e", "CAP_802e1", "DED_002e" })
            if (SabberStoneCore.Actions.FollowRules.ShapeOf(SabberStoneCore.Model.Cards.FromId(id)) != followShape
                || !SabberStoneCore.Actions.FollowRules.IsGrantCard(id))
                throw new InvalidOperationException("catalogs: FollowRules does not read enchant-grant-shapes row " + id + " as a follow grant.");
        if (SabberStoneCore.Actions.FollowRules.OneTurnFollow(SabberStoneCore.Model.Cards.FromId("DED_002e"))
            || !SabberStoneCore.Actions.FollowRules.OneTurnFollow(SabberStoneCore.Model.Cards.FromId("CAP_002e")))
            throw new InvalidOperationException("catalogs: OneTurnFollow misses the oneTurn=false row DED_002e.");
        if (SabberStoneCore.Actions.FollowRules.ShapeOf(SabberStoneCore.Model.Cards.FromId("EDR_469e"))
            != SabberStoneCore.Actions.FollowRules.GrantShape.TriggerVisual)
            throw new InvalidOperationException("catalogs: FollowRules does not read EDR_469e as trigger-visual.");
        if (SabberStoneCore.Actions.FollowRules.IsGrantCard("GBL_999e"))
            throw new InvalidOperationException("catalogs: IsGrantCard must not claim the card-state row GBL_999e.");

        // opponent-turn-clock：逐原型终结回合分布（round-7 采样 4200 局普查的先验表，对抗轮的对手时钟特征原料）。
        // 原型名不进卡表，只验字段齐、行数、分位数单调与占比范围。
        if (!SabberStoneCore.Loader.Catalogs.TryGet("opponent-turn-clock", out var clock)
            || !clock.TryGetProperty("archetypes", out var clockRows))
            throw new InvalidOperationException("catalogs: opponent-turn-clock is missing or has no archetypes section.");
        int clockN = 0;
        foreach (var row in clockRows.EnumerateObject())
        {
            clockN++;
            if (!row.Value.TryGetProperty("n", out var n) || n.GetInt32() <= 0)
                throw new InvalidOperationException("catalogs: opponent-turn-clock row without positive n: " + row.Name);
            if (!row.Value.TryGetProperty("p25", out var p25) || !row.Value.TryGetProperty("p50", out var p50)
                || !row.Value.TryGetProperty("p75", out var p75))
                throw new InvalidOperationException("catalogs: opponent-turn-clock row missing quantiles: " + row.Name);
            if (p25.GetInt32() > p50.GetInt32() || p50.GetInt32() > p75.GetInt32() || p25.GetInt32() < 1 || p75.GetInt32() > 100)
                throw new InvalidOperationException("catalogs: opponent-turn-clock quantiles not monotonic or out of range: " + row.Name);
            if (!row.Value.TryGetProperty("ge30_share", out var ge) || ge.GetDouble() is < 0 or > 1)
                throw new InvalidOperationException("catalogs: opponent-turn-clock ge30_share out of [0,1]: " + row.Name);
        }
        if (clockN != 32)
            throw new InvalidOperationException($"catalogs: opponent-turn-clock has {clockN} archetype rows, expected 32.");
    }
}
