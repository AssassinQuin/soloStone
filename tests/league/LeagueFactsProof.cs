using SabberStoneCore.CardSets.Client;
using SabberStoneCore.Config;
using SabberStoneCore.Enums;
using SabberStoneCore.Loader;
using SabberStoneCore.Model;

// 狂野联赛卡（docs/WILD_LEAGUE_TRACKER.md 的 M1）。自带卡牌文件里没有的卡要进注册表且不进任何池；
// 校正版只在联赛对局里存在，永远不是注册表里的那张。检查信息用英文：有些 Windows 终端会把中文输出显示成乱码。
internal static class LeagueFactsProof
{
    // 联赛卡的 ID 直接取定义文件，不取引擎里的集合：证明的对象是“文件里的每一张”。
    private static readonly HashSet<string> LeagueIds = new(LeagueFacts.Cards.Overlay.Cards.Select(d => d.CardId), StringComparer.Ordinal);

    [GroupProof("league-facts")]
    internal static void Run()
    {
        Registry();
        Corrections();
        Console.WriteLine($"PASS league facts: {LeagueIds.Count} league cards in the registry and in no pool, "
            + $"{LeagueFacts.Patch.Overlay.Cards.Length} corrections only in league games");
    }

    // 两副 30 张相同牌的牌表，固定种子、不洗牌。league 为 true 时是联赛对局。
    private static Game LeagueGame(bool league, string deckCard)
    {
        var deck = Enumerable.Repeat(Cards.FromId(deckCard), 30).ToList();
        return new Game(new GameConfig { StartPlayer = 1, RandomSeed = 1, Shuffle = false, Logging = false,
            FormatType = FormatType.FT_WILD, WildLeague = league, Player1Deck = deck, Player2Deck = deck });
    }

    private static void Registry()
    {
        // 期望值的依据：这个数是 facts/league/wild.json 里的张数，由 tools/gen_league_facts.py 从卡表和 facts/league/tokens.txt 生成——对手池里的 415 张，
        // 加上 facts/league/tokens.txt 里的衍生牌。之前是 415（T2 的两张代币已经在那 415 张里）；
        // batch-13-druid 往 tokens.txt 加了 16 张（抉择、选择三次的选项牌、纯净龙巢、延后触发的载体和附魔）；
        // 2026-12-10 补战士第 1 批时 tokens.txt 又加了四个衍生（WW_372t 和三个附魔 TSC_940e2、DEEP_020e、VAC_340e），所以是 435。
        // 再往 tokens.txt 加牌时按文件里的实际张数改（grep -c '"id": ' facts/league/wild.json）。
        // 2026-12-12 注能（E1 之后的第一个机制）往 tokens.txt 加了两张「已注能」版（REV_938t、REV_933t），所以是 590。
        // 同一天第二批机制（压轴、法力渴求、快速射击、熔锻、腐化、微型化/巨型化、绽放）往 tokens.txt 加了 13 张衍生牌，所以是 603。
        // 同一天晚上副牌组（E10：乐队经理、齐利亚斯豪华版3000型）往 tokens.txt 加了三张：递归模块 TOY_330t92、病毒模块 TOY_330t96
        // （环境统计里没有牌表用它们，所以不在对手池里）和能量模块的附魔 TOY_330t94e，所以是 606。
        // 同一天夜里泰坦（E12a：灭世泰坦萨格拉斯）往 tokens.txt 加了七张：传送门 TTN_960t、三个技能牌、小鬼 TTN_960t6 和
        // 军团入侵的两个附魔（地狱火 TTN_960t5 引擎自带的定义文件里已有，不用补），所以是 613。
        // 同一天夜里泰坦的另外四个（E12b：艾欧娜尔、阿曼苏尔、高戈奈斯、脱困尤格-萨隆）往 tokens.txt 加了十三张：
        // 前三个泰坦各三张技能牌，艾欧娜尔另有永恒古树 TTN_903t4（阿曼苏尔的附魔 TTN_429e 和混乱触须 YOG_514
        // 引擎自带文件里已有行为，不用补），所以是 626。
        // 同一天夜里星舰（E13：超级电容器、恶火）往 tokens.txt 加了六张：超级电容器的附魔 SC_405e、恶火的变身目标
        // 恶蝠 SC_412t 和它的两个伺服器附魔、两艘星舰 SC_999t（战列巡航舰）和 GDB_100t2（流亡者的希望），所以是 632。
        // 2026-12-13 孤胆游侠雷诺（WW_0700，单卡缺口的第一张）往 tokens.txt 加了九张：英雄技能手枪 WW_0700p、七种子弹 WW_0700p1 到
        // WW_0700p7（奥术、冰霜、火焰、神圣、自然、暗影、邪能；神圣的附魔 WW_0700p4e1 排在神圣后面），所以是 641。
        // 同一天感知宝珠（SCH_259，E15 回合开始的选择的第一个样本）往 tokens.txt 加了一张：衍生牌新的命运 SCH_259t，所以是 642。
        // 同一天剑圣奥卡尼（TSC_032，E16 反制的第一个样本）往 tokens.txt 加了两张：选项反制随从 TSC_032t 和反制法术 TSC_032t2，所以是 644。
        // （异议 MAW_006 是对手池里原来就有的一行，只补了行为，不加行。）
        // 同一天夜里野性之心古夫（AV_205，E19 的第一个样本）往 tokens.txt 加了三张：英雄技能培育 AV_205p 和它的两张选项牌
        // 冰雪绽放 AV_205a、山谷植根 AV_205pb，所以是 647。
        // 2026-12-13 类 F（现有效果拼起来的五张）：智慧圣契的附魔 BT_025e、大主教奈丽的英雄技能 GDB_846hp，所以是 649。
        // 2026-12-13 类 A（牌族，E21）往 tokens.txt 加了十张：奥尔多侍从 BT_020e、斩星巨刃 GDB_726e、光子炮台的奖励 SC_755e、
        // 建造水晶塔 SC_755e2、护盾充能器 SC_759e、坑道虫 SC_015e、明澈圣契 GDB_137e1、神性圣契 GDB_138e 和 GDB_138e2、孵化池 SC_000te，所以是 659；2026-12-13 夜类 B 先把 29 张衍生牌补进 tokens.txt（凯瑞甘 SC_003、SC_003t、SC_003te、SC_004hp，库尔特鲁斯 AV_204p、AV_204e、AV_204t2，晨拥 AV_200p2，塔维什 AV_113p、AV_113t1、t2、t2e、t3、t3t2、t7、t8、t9、t9e，布鲁坎 AV_258p、p2、pt、pt3、pt4、pt7、t、t2、t3、t4、t6），所以是 688；2026-12-13 夜类 D、E、C 再补八张（梅尔特拉尼克斯 MAW_014e2、脱罪力证 REV_504e、铁匠锤 DED_527e 三个附魔，寻求指引 SW_433t、SW_433t2、SW_433t3、SW_433t3a，混调师 VAC_523t），所以是 696。
        // 2026-12-14 恩佐斯的召唤（BE_017t3「发现并召唤一个法力值消耗大于或等于（5）点的亡语随从」）发现池的第一类往 tokens.txt 加了 20 张：12 张不在对手池里的
        // 可收集卡（火刃侍僧 BAR_072、龙喉巡天者 BT_726、沼泽兽 REV_012、火圈鬼母 DMF_533、邪鬼皇后 TOY_914、石裔干将 REV_375、改进型恐惧魔王 BT_304、强音雷象 ETC_086、
        // 裂肤石像鬼 RLK_029、巨型猫头鹰 AV_704、罪奔者 REV_251、淤泥喷射者 WON_128）和 8 张衍生牌（BAR_072t、BT_726t、REV_012t、DMF_533t、TOY_914t、REV_375t、BT_304t、
        // WON_128t），所以是 716。同一类里的卡塔图防御者（ULD_208）、八爪巨怪（ULD_177）定义在自带的文件里，不占行。
        // 同一天第二批（负责人定了「剩下的都做」）往 tokens.txt 加了 55 张：25 张可收集卡（积木魔像 MIS_314、积雷母舰 TSC_645、魔药始祖龙 SCH_711、羁押装置 TTN_700、
        // 过气明星 ETC_349、铁锈特使拉斯维克斯 YOP_004、军团士兵 AV_130、塞拉赞恩 DEEP_036、娃娃机 DMF_069、流形泥浆怪 RLK_540、白骨领主霜语 RLK_591、无敌 RLK_592、
        // 感染的食尸鬼 RLK_653、血肉巨兽 RLK_830、浮夸的大四学长 SCH_709、游戏主持奈姆希 TOY_524、艾萨拉的哨兵 TSC_919、科隆加恩 TTN_330、艾雅·黑掌 WON_136、
        // 瓦斯坦恩·鹿盔 WON_345、星系远征军 GDB_862、维伦 GDB_131、战争之骑士瑞文戴尔 NX2_034、侏儒飞行员诺莉亚 TOY_100、奥 BT_735）和 30 张衍生牌（各自附魔、
        // 骑士和 Prime 的衍生、奥的灰烬 BT_735t 等；青玉魔像 CFM_712_t01 和阿努比萨斯之力 ULD_183e 的定义在自带的文件里、不占行；蛋里有什么 DRG_086e 走校正行、也不占行），所以是 770。
        // 2026-12-15 重演对账的四张阻塞卡加 7 张：制造法力饼干 YOP_019 和它的饼干 YOP_019t、自然研习 SCH_333 和它的附魔 SCH_333e、
        // 骨网之卵 SCH_147 和它的蜘蛛 SCH_147t、变异生命体 GDB_321，所以是 777。
        // 同日六组并发补齐重演对账清单再加 31 张（G1 的四张有定义没行为、不占行）：G2 发现家族 安插证据 REV_313+REV_313e、和善的银行职员
        // WW_384、旅行社职员 VAC_438、亮石旋岩虫 DEEP_024+DEEP_024t、无底玩具箱 TOY_851；G3 弃牌亡语 厨师曲奇 DED_522+DED_522t、邪恶低语
        // DMF_119+DMF_119e、魔鬼交易 RLK_211+RLK_211t、恶魔交易 WORK_014、石英碎击槌 DEEP_016；G4 费用计数 幽影猫头鹰 DMF_060、散布消息
        // ETC_384、阿肯尼特的启示 GDB_852、渊誓者法警 MAW_028、死亡甲虫 NX2_010+NX2_010e、脊针爬虫 SC_023；G5 随机杂项 烟火技师 ETC_540、
        // 玩具故障 MIS_107、并鳍奇兵 TSC_960、凯丽娅·邪魂 AV_267、白银之手新兵变体 CS2_101t2；G6 复杂机制 失火 WORK_026+WORK_026e、时光大盗
        // 姆诺兹多 WON_066、海绵斧 MIS_101，所以是 808。2026-12-18 重演对账的四张缺卡又加 10 张（重演库里
        // 真实对局打到了它们）：食物大战 VAC_533+主菜 VAC_533t、被诅咒的流浪者 BT_703+被诅咒的阴影 BT_703t、
        // 隐秘咒术师 DMF_106、梦想策划师杰弗里斯 WORK_027+三条旅行路线 WORK_027t1/t2/t3，外加旅行路线池里的
        // 娜塔莉·塞林 EX1_198（EX1_197 已有行），所以是 818。2026-12-19 又加 8 张奇利亚斯画法框
        // TOY_330t5..t12（真实对局里组装体的实体 id 就是画法框；t5 是注册表里本来就有的白板卡、不占新行），
        // 实际加 7 行，所以是 825。同日第二批（今天的新对局打到了它们）：桥上坚守 AV_338+两附魔、正义圣契
        // BT_011+附魔+公正裁决、希望圣契 BT_024+守卫、灰舌战主、真言术：盾改+附魔、侧翼指挥官穆维里克+附魔
        // +双足飞龙（行为等 E34 的引擎钩子）、菲里克·飞刺等四张无行卡不走行、希亚克·茨奇+11 张第一版池卡、
        // 攀岩伙伴、阿努巴拉克+蛛魔、掘墓人、农场帮工、电车难题+电车、玉莲魔像四档，共 33 行，加组 2 的八行（暗月彩票 DMF_057+o、 DMF_733、GDB_141、REV_377、RLK_659+e、TID_080），再加玉莲魔像四档（JAIL_504tt01/04/07/20，vanilla 行），所以是 870。
        // 874 之后（2026-12-20）：负责人的 8 份成型牌表进池（data/league/owner-lists.json，metapool 合并），
        // 新池卡的行 +26；大萨满（big-shaman）按裁定从池里删除，其近似卡池吊着行的六张注册卡转进
        // tokens.txt（+6）＝900。同日 28 张无行为卡（六新原型+两并版的牌表卡）按 A 类实现（+32 行，
        // 其中 8 行是四组卡代理挂账的衍生：ETC_098t、MAW_005t、REV_378e、VAC_927e、REV_316t、REV_934e、
        // RLK_593e、TTN_753t）＋组 A 的 8 行（SW_031t/t2/t7/t7e/t8、SCH_270e、YOP_024t、SCH_301e）＝916。
        // 918（2026-12-21）：进池修复批（负责人拍板的队列①）经 tokens.txt 补进引擎整张没有的
        // REV_845、CORE_REV_845（不稳定的骷髅及其 Core 重印；Victor/Nefarius 的池串引用着它们）。
        // 938（2026-12-21 晨）：新对局 2026_12_20_10_32_41 重演缺卡的 11 张主牌 EX1_195、SCH_708、DMF_707、
        // ONY_028、SW_094、TID_004、WW_365、WW_808、YOD_014、WORK_015、YOD_038 和它们的 9 个衍生/附魔（EX1_195e、
        // SCH_708t、ONY_028t、TID_004e、TID_004e2、WW_365e、WW_808e、WORK_015e、YOD_038t）进 tokens.txt。
        Proof.Check(LeagueFacts.Cards.Overlay.Cards.Length == 938, "938 league cards in the file");
        // 416：牧师第 1 批（batch-09）给真爱永恒（ETC_335）补了它的附魔 ETC_335e（tokens.txt），415 加 1。
        // 413 张联赛新卡，加 6 个衍生牌：CS3_002t、SW_075t 和第 14 批圣骑士的 WW_051t、VAC_916t2、VAC_916t3、WW_337t。
        // 415 是前一批（T2）之后的张数；04 中立（第 1 批）的 15 张衍生（BG31_BOBt..t4、VAC_702t..t4、
        // WW_331t、BAR_074e、JAM_034e、TOY_518e、VAC_938e、REV_015t、WC_030e）进了 facts/league/tokens.txt，
        // facts/league/wild.json 由 tools/gen_league_facts.py 重新生成，430 张。
        // batch-13-druid 往 tokens.txt 加了 16 张（抉择、选择三次的选项牌、纯净龙巢、延后触发的载体和附魔），所以是 431。
        // batch-05-neutral-2 又加了 13 张（火花机器人的 8 个代币、三张附魔、奶酪），所以是 444。
        // 再往 tokens.txt 加牌时按文件里的实际张数改（grep -c '"id": ' facts/league/wild.json）。
        // 421 = 415（上一批时的张数）+ 6：batch-11-rogue 往 facts/league/tokens.txt 里补了 6 个衍生/附魔定义
        // （ETC_076t、WC_016e、WC_016e2、REV_939e、TID_078e、TTN_726e），gen_league_facts.py 重新生成的文件多了这 6 张。
        // 422：牧师第 2 批（batch-10）补了 6 个衍生物（tokens.txt）：黑暗幻象 RLK_816t3（会进手牌的法术），
        // 和行为附魔 AV_324e2、AV_324e3、REV_290e、WON_065e、VAC_957e。
        // 413 张联赛新卡，加 13 个衍生牌：CS3_002t、SW_075t、第 14 批圣骑士的 WW_051t、VAC_916t2、VAC_916t3、WW_337t，
        // 和第 15 批法师的 BAR_546e、TOY_373t、VAC_520t、VAC_520t2、VAC_524e、VAC_524e2、VAC_428e。
        // 期望值的依据：定义文件的行数，文件由生成器从卡表和 facts/league/tokens.txt 生成。原来是 415 张；
        // 2026-12-10 补战士第 1 批时 tokens.txt 加了四个衍生（WW_372t 和三个附魔 TSC_940e2、DEEP_020e、VAC_340e），
        // 文件变成 419 张；2026-12-11 补战士第 2 批时又加了七个附魔（CS3_008e、BT_124e、REV_332e、TTN_811e、
        // JAM_013e、BAR_847e、ETC_417e），文件变成 426 张。往 tokens.txt 里再加衍生时这个数跟着变。
        // 2026-12-10 术士（第 12 批）又加了 21 张衍生（三杯饮料 VAC_951t/t2、乐章 ETC_085t..t8 和
        // ETC_085e/e2/ETC_t8t、淤泥桶 WW_044t、恶魔研习 SCH_158e/e2、回声 JAM_031e、恶魔哲学 SCH_702e、
        // 任务线 SW_091t/t3/t4 和 SW_091t5），451 张。
        // 435 = 421（上一批时的张数）+ 14：batch-18-deathknight 往 facts/league/tokens.txt 里补了 14 个衍生/附魔定义
        // （JAM_006e、DEEP_017e、TOY_826e、RLK_051e、NX2_036t、RLK_018t、RLK_730e、TTN_850e1、TTN_450t、TTN_450t2、
        // TTN_450t3、TTN_450e、VAC_514t、YOG_511e），gen_league_facts.py 重新生成的文件多了这 14 张。
        // HERO_11、HERO_11bp、HERO_11bpt、ICC_900t 引擎自带的 overlay 里已有定义，数值和卡表一致，不再补。
        // 430：萨满第 3 批（batch-17）补了 8 个衍生物（tokens.txt）：麦芽岩浆的后两杯 VAC_323t、VAC_323t2，
        // 风暴阻塞者 YOD_041t、九蛙魔杖 WW_010t 和它的蛙 WW_010hexfrog，行为附魔 WON_090e、ETC_813e、BT_101e。
        // 2026-12-12 补恶魔猎手第 16 批再加十二个衍生（任务线两阶段 SW_039t、SW_039t3、两张奖励/战吼附魔 SW_039te、
        // SW_039t3_te、奖励随从 SW_039t3_t、法力燃烧 BT_753e、处理证据 REV_507e、降落伞 VAC_933t、敏捷咒符附魔
        // SW_041e2、哀伤之弦 ETC_399e，外加卡表里本来就有的突袭海盗 CAP_105t 和邪翼蝠 BT_922t 两个代币），文件变成 438 张。
        // 451 = 435（上一批时的张数）+ 16：batch-19-hunter 往 facts/league/tokens.txt 里补了 16 个衍生/附魔定义
        // （VAC_408e、VAC_409e、WC_007e、RLK_828e、TTN_078e、TTN_081t、WW_806t、WW_815e、REV_360t、REV_360t1、
        // REV_360t2、REV_360t4、TOY_353e、NX2_013t、NX2_013t2、NX2_013t3），gen_league_facts.py 重新生成的
        // 文件多了这 16 张。灵种的三张休眠显示附魔（REV_360te/t1e/t2e）引擎用自己给随从打的休眠计时标签显示，
        // NX2_014e 本批行为用不上，都没有补定义。BAR_035t、NEW1_032/033/034 引擎自带定义里已有，不再补。
        // 2026-12-11 中立（第 3 批）加了 23 张衍生（格里伏塔的七对护符 VAC_959t01..t10 和三张附魔
        // VAC_959t01e/t01e2/t06e、邪爆巨像 BT_155t、分裂星岩 GDB_331t1..t3、军团之力 GDB_145e2、
        // 静逝无声 YOP_012e），474 张。
        // 校正卡的张数不写死。卡表每更新一次都可能变：2026-12-10 上游更新后多了 BE_009（费用 9 改 10）、BE_349（召唤的元素
        // 2/2 改 2/1）和它的衍生牌 BE_349t。张数由 python tools/league/carddb.py diff 报告；这里查的是每一张的性质。
        Proof.Check(LeagueFacts.Patch.Overlay.Cards.Length > 0, "the league patch file holds corrections");
        foreach (var definition in LeagueFacts.Cards.Overlay.Cards)
        {
            var card = Cards.FromId(definition.CardId);
            Proof.Check(card != null && card.AssetId == definition.DbfId && card.Name == definition.Name,
                "league card is in the registry under its own id: " + definition.CardId);
            Proof.Check(LeagueFacts.IsLeagueAdded(definition.CardId), "league card stays out of the legacy pools via the added-id ledger: " + definition.CardId);
            // 有登记行为的联赛卡才标成已实现：校正卡的行为经 RegisterId 记的是 id，联赛新卡和代币经 Register 记的是 dbfId。
            bool registered = EffectModules.LeagueByCardId.Contains(definition.CardId) || EffectModules.ByDbfId.ContainsKey(definition.DbfId);
            Proof.Check(card.Implemented == registered, "a league card is implemented exactly when a behaviour is registered: " + definition.CardId);
        }
        // 注册表里必须只有“上游来源的卡 + 联赛卡”。上游来源按文件和目录数，不写死总数：
        // 套件会提供经典卡目录的缓存，注册表因此比单独跑时多几张。
        var upstream = new HashSet<string>(CardFacts.Embedded.Cards.Select(e => e.Id), StringComparer.Ordinal);
        foreach (var row in CardFacts.Embedded.Overlay.Cards) upstream.Add(row.CardId);
        foreach (var classic in ClassicMatchCatalog.Load()) upstream.Add(classic.Id);
        upstream.Remove("HERO_01c");     // 纯装饰用的英雄，Cards 加载完就把它去掉了
        upstream.UnionWith(LeagueIds);
        // 归一(Loader/CardAliases.cs): 别名卡按正主解析, Bind 把它们从注册表删掉(硬币印制版、皮肤技能白板
        // CS1h_001_H1/H2/H3、CS2_017_HS1/2/3 这类), 期望集同样不再要求它们。
        upstream.ExceptWith(CardAliases.Entries.Select(e => e.Id));
        // 来源里的卡一张都不能少；多出来的只能是联赛卡。跑在后面的 proof 面对的注册表已经被动过：
        // 有的 proof 会往里装几张合成卡（dbfId 为负数），它们不算超出范围。
        var registry = Cards.All.Select(c => c.Id).ToHashSet(StringComparer.Ordinal);
        var missing = upstream.Except(registry).Take(6).ToList();
        var unexpected = registry.Except(upstream).Where(id => Cards.FromId(id).AssetId > 0).Take(6).ToList();
        Proof.Check(missing.Count == 0 && unexpected.Count == 0,
            $"the registry holds the upstream cards and the league cards: {Cards.Count};"
            + $" missing: [{string.Join(", ", missing)}] unexpected: [{string.Join(", ", unexpected)}]");
        // Cards 上能拿到的每一个池。联赛卡即使以后有了行为，也不能出现在这里。
        // 例外（2026-12-11，batch-18-deathknight）：死骑没有冻结的 V1 池，引擎按注册表现算一个活池
        // （Cards.Wild[DEATHKNIGHT]，Cards.cs 里 DH 同款），这一批的真实狂野死骑卡按设计就在里面。
        // 这里继续钉住的是“联赛卡不得混进遗留随机池”，所以只跳过死骑这一个类的活池，其余每个池照旧。
        // 2026-12-13（类 A）：活池收的是「死骑牌组能放的卡」（Model/Cards.cs 用 CardClassRules.IsAllowedInDeck），多职业的异虫牌
        // （SC_000、SC_010、SC_015）也在里面，按 c.Class 挑不出来，所以这里用同一个谓词跳过。
        var pools = Cards.AllStandard.Concat(Cards.AllWild)
            .Concat(Cards.Standard.Values.SelectMany(cards => cards).Where(c => !SabberStoneCore.Actions.CardClassRules.IsAllowedInDeck(c, CardClass.DEATHKNIGHT)))
            .Concat(Cards.Wild.Values.SelectMany(cards => cards).Where(c => !SabberStoneCore.Actions.CardClassRules.IsAllowedInDeck(c, CardClass.DEATHKNIGHT)))
            .Concat(Cards.CostMinionCards(FormatType.FT_STANDARD).Values.SelectMany(cards => cards))
            .Concat(Cards.CostMinionCards(FormatType.FT_WILD).Values.SelectMany(cards => cards))
            .Concat(Cards.BasicTotems);
        var offenders = pools.Where(c => LeagueIds.Contains(c.Id)).Select(c => c.Id).Distinct().Take(6).ToList();
        Proof.Check(offenders.Count == 0, $"no pool offers a league card: [{string.Join(", ", offenders)}]");
    }

    private static void Corrections()
    {
        foreach (var patch in LeagueFacts.Patch.Overlay.Cards)
        {
            string id = patch.CardId;
            // 附魔不进牌库，开不了局（2026-12-14：蛋里有什么 DRG_086e 是第一张校正的附魔）。牌库摆一张普通白板开局，
            // 校正版照样在联赛对局里换上，标签的比对和下面一样做。
            Game enchantGame = null;
            if (Cards.FromId(id).Type == CardType.ENCHANTMENT)
                enchantGame = LeagueGame(true, MechanicProof.Wisp);
            string deckCard = enchantGame == null ? id : MechanicProof.Wisp;
            var shipped = Cards.FromId(id);
            var corrected = LeagueFacts.Resolve(enchantGame ?? LeagueGame(true, deckCard), shipped);
            Proof.Check(ReferenceEquals(LeagueFacts.Resolve(enchantGame == null ? LeagueGame(false, id) : LeagueGame(false, deckCard), shipped), shipped),
                "switch off leaves the card alone: " + id);
            Proof.Check(ReferenceEquals(LeagueFacts.Resolve(null, shipped), shipped), "no game leaves the card alone: " + id);
            Proof.Check(!ReferenceEquals(corrected, shipped) && corrected.Id == shipped.Id && corrected.AssetId == shipped.AssetId,
                "the engine definition keeps the card identity: " + id);
            Proof.Check(corrected[GameTag.CARD_SET] == shipped[GameTag.CARD_SET], "the engine definition keeps the card set: " + id);
            // 定义文件里的标签号就是官方编号：48 费用、45 生命、47 攻击。
            foreach (var tag in patch.Entity.Tags)
                if (tag.GameTag != GameTag.CARDNAME && tag.GameTag != GameTag.CARDTEXT && tag.GameTag != GameTag.CARD_SET)
                    Proof.Check(corrected[tag.GameTag] == (int)tag.TagValue, $"the engine definition carries tag {(int)tag.GameTag} from the card table: {id}");
            // 卡表（狂野）是数值与文本的唯一权威，引擎装载出的定义必须与它一致。装载有三种形态：
            // ① 行为写在 wild-patch 行装出的定义上（LOOT_017、DRG_086e）：Power 是自己的一份（引用不同）且已实现——
            //    装出来的卡不丢行为。
            // ② 无行为的卡（BE_013t5，卡表 2/2）：两边 Power 都是 null，只要求装出的定义已实现。
            // ③ 上游 CardsGen 实现的卡：Power 与 Implemented 照原卡走（UseBehaviourFrom 的引用复制）。
            if (corrected.Power != null || shipped.Power != null)
            {
                if (EffectModules.LeagueByCardId.Contains(id))
                    Proof.Check(!ReferenceEquals(corrected.Power, shipped.Power) && corrected.Implemented,
                        "the card's engine definition carries its own behaviour: " + id);
                else
                    Proof.Check(corrected.Power == shipped.Power && corrected.Implemented == shipped.Implemented,
                        "the engine definition keeps the implemented behaviour: " + id);
            }
            else
                Proof.Check(corrected.Implemented && corrected.Power == null && shipped.Power == null,
                    "the behaviour-less card is implemented with no Power: " + id);
            Proof.Check(ReferenceEquals(Cards.FromId(id), shipped), "the registry card is never corrected in place: " + id);
        }
        // 新卡在任何对局里就是它自己。挑一张能进牌表的牌（第一行现在可能是一张附魔：tokens.txt 的新行排在最前）。
        var added = Cards.FromId(LeagueFacts.Cards.Overlay.Cards.First(c => Cards.FromId(c.CardId).Type == CardType.MINION).CardId);
        Proof.Check(ReferenceEquals(LeagueFacts.Resolve(LeagueGame(true, added.Id), added), added), "a league card resolves to itself");

        // 挑一张费用真的变了的校正卡，用整局对局证明发下来的牌是哪一版。
        var recosted = LeagueFacts.Patch.Overlay.Cards.First(p => p.Tags[((int)GameTag.COST).ToString()] != Cards.FromId(p.CardId)[GameTag.COST]);
        int shippedCost = Cards.FromId(recosted.CardId)[GameTag.COST], leagueCost = recosted.Tags[((int)GameTag.COST).ToString()];
        foreach (bool league in new[] { true, false })
        {
            var game = LeagueGame(league, recosted.CardId);
            game.StartGame();
            var dealt = game.Player1.DeckZone.Concat(game.Player1.HandZone).ToList();
            Proof.Check(dealt.Count == 30 && dealt.All(c => c.Card.Cost == (league ? leagueCost : shippedCost)),
                $"a {(league ? "league" : "ordinary")} game deals the {(league ? "corrected" : "shipped")} {recosted.CardId}");
            Proof.Check(game.CloneForSimulation(1).WildLeague == league, "clones carry the switch");
        }

        // 补丁改到的衍生牌：2026-12-10 附眼战槌（BE_349）召唤的元素从 2/2 改成 2/1。BE_349t 进了校正，
        // 联赛对局里召唤出来的是 2/1；普通对局不动自带的定义，还是 2/2。
        foreach (bool league in new[] { true, false })
        {
            var game = LeagueGame(league, "BE_349");
            game.StartGame();
            var elemental = LeagueCardsProof.Summon(game, "BE_349t");
            Proof.Check(elemental.AttackDamage == 2 && elemental.Health == (league ? 1 : 2),
                $"a {(league ? "league" : "ordinary")} game summons BE_349t as a 2/{(league ? 1 : 2)} Elemental");
        }
    }
}
