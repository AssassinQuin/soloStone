using System;
using SabberStoneCore.Model;

namespace SabberStoneCore.CardSets.Client.Sets.League
{
    /// <summary>
    /// 狂野联赛卡的行为登记表，经 <see cref="EffectModules.ApplyLeague"/> 进来（Loader.CardContainer 在
    /// LeagueFacts.Bind 之后调用）。联赛自己的新卡和代币没有校正定义，走 <c>register</c>；
    /// 校正卡走 <c>registerId</c>：拿的是校正版，配上去的新 Power 动不到注册表那张，普通对局仍是自带行为。
    /// </summary>
    internal static class LeagueCards
    {
        internal static void Apply(Action<int, string, Action<Card>> register, Action<string, Action<Card>> registerId)
        {
            // 校正卡：行为只配在联赛对局用的校正版上。
            registerId("LOOT_017", DarkPact.Configure);
            registerId("LOOT_417", Cataclysm.Configure);
            register(RitualOfDoom.DemonDbfId, RitualOfDoom.DemonId, card => card.Implemented = true);   // 5/5 恶魔，没有行为
            register(FromTheDepths.EnchantDbfId, FromTheDepths.EnchantId, FromTheDepths.ConfigureEnchant);
            register(DeepminerBrann.EnchantDbfId, DeepminerBrann.EnchantId, DeepminerBrann.ConfigureEnchant);
            register(HammTheHungry.EnchantDbfId, HammTheHungry.EnchantId, HammTheHungry.ConfigureEnchant);
            register(BoombossThogrun.TntDbfId, BoombossThogrun.TntId, BoombossThogrun.ConfigureTnt);
            register(LoveEverlasting.EnchantDbfId, LoveEverlasting.EnchantmentId, LoveEverlasting.ConfigureEnchantment);
            register(Showdown.OutlawDbfId, Showdown.OutlawId, card => card.Implemented = true);   // 3/3 歹徒，没有行为
            register(DivineBrew.SecondDbfId, DivineBrew.SecondId, DivineBrew.ConfigureSecond);
            register(DivineBrew.LastDbfId, DivineBrew.LastId, DivineBrew.ConfigureLast);
            register(SpiritOfTheBadlands.MirageDbfId, SpiritOfTheBadlands.MirageId, SpiritOfTheBadlands.ConfigureMirage);
            register(95406, "JAM_034e", card => EnemySpellTax.ConfigureTax(card, 2));
            register(ParachuteBrigand.DbfId, "DRG_056", ParachuteBrigand.Configure);
            for (int i = 0; i < DroneDeconstructor.Sparkbots.Length; i++)
                register(DroneDeconstructor.SparkbotDbfIds[i], DroneDeconstructor.Sparkbots[i],
                    card => card.Implemented = true);   // 1/1 磁力火花机器人，额外效果（关键词）在定义里
            register(Breakdance.DancerDbfId, Breakdance.DancerId, card => card.Implemented = true);   // 1/1 突袭的舞者，没有行为
            register(SisterSvalna.VisionDbfId, SisterSvalna.VisionId, SisterSvalna.ConfigureVision);
            register(64430, "SW_108", Sets.FirstFlame.Configure);
            register(BloodsailDeckhand.EnchantDbfId, BloodsailDeckhand.EnchantId, BloodsailDeckhand.ConfigureEnchant);
            register(CorsairCache.EnchantDbfId, CorsairCache.EnchantId, CorsairCache.ConfigureEnchant);
            register(AnimaExtractor.EnchantDbfId, AnimaExtractor.EnchantId, AnimaExtractor.ConfigureEnchant);
            register(OdynPrimeDesignate.EnchantDbfId, OdynPrimeDesignate.EnchantId, OdynPrimeDesignate.ConfigureEnchant);
            register(JamSession.EnchantDbfId, JamSession.EnchantId, JamSession.ConfigureEnchant);
            register(Rokara.EnchantDbfId, Rokara.EnchantId, Rokara.ConfigureEnchant);
            register(BlackrockNRoll.EnchantDbfId, BlackrockNRoll.EnchantId, BlackrockNRoll.ConfigureEnchant);
            register(MiningCasualties.RecruitDbfId, MiningCasualties.RecruitId, MiningCasualties.ConfigureRecruit);   // 白银之手新兵，白板
            register(Plagues.GhoulDbfId, "ICC_900t", Plagues.ConfigureGhoul);   // 2/2 亡灵食尸鬼，白板
            register(BrilliantMacaw.DbfId, BrilliantMacaw.Id, BrilliantMacaw.Configure);
            register(StaffOfTheNineFrogs.DbfId, StaffOfTheNineFrogs.Id, StaffOfTheNineFrogs.Configure);
            register(StaffOfTheNineFrogs.FrogDbfId, StaffOfTheNineFrogs.FrogId, NineFrogsFrog.Configure);
            register(PebblyPage.EnchantDbfId, PebblyPage.EnchantId, Pebbled.Configure);
            register(LeagueWindfury.DbfId, LeagueWindfury.Id, LeagueWindfury.Configure);
            register(LeagueRockbiter.DbfId, LeagueRockbiter.Id, LeagueRockbiter.Configure);
            register(VividSpores.EnchantDbfId, VividSpores.EnchantId, Glowcapped.Configure);
            register(CriminalLineup.DbfId, CriminalLineup.Id, CriminalLineup.Configure);
            register(Overdraft.DbfId, Overdraft.Id, Overdraft.Configure);
            register(JazzBass.EnchantDbfId, JazzBass.EnchantId, ElectricSlide.Configure);
            register(EyeOfTheStorm.TokenDbfId, Stormblocker.Id, Stormblocker.Configure);
            register(ManaBurn.EnchantDbfId, ManaBurn.EnchantId, ManaBurn.ConfigureEnchant);
            register(DisposeOfEvidence.EnchantDbfId, DisposeOfEvidence.EnchantId, DisposeOfEvidence.ConfigureEnchant);
            register(FinalShowdown.RewardEnchantDbfId, FinalShowdown.RewardEnchantId, FinalShowdown.ConfigureRewardEnchant);
            register(FinalShowdown.KurtrusDbfId, FinalShowdown.KurtrusId, FinalShowdown.ConfigureKurtrus);
            register(FinalShowdown.KurtrusEnchantDbfId, FinalShowdown.KurtrusEnchantId, FinalShowdown.ConfigureKurtrusEnchant);
            register(PatchesThePilot.ParachuteDbfId, PatchesThePilot.ParachuteId, PatchesThePilot.ConfigureParachute);
            register(SigilOfAlacrity.EnchantDbfId, SigilOfAlacrity.EnchantId, SigilOfAlacrity.ConfigureEnchant);
            register(HalveriaDarkraven.EnchantDbfId, HalveriaDarkraven.EnchantId, HalveriaDarkraven.ConfigureEnchant);
            register(127018, "CAP_105t", card => card.Implemented = true);   // 1/1 突袭海盗（顶替冲锋海盗代币），白板
            register(56592, "BT_922t", card => card.Implemented = true);     // 1/1 邪翼蝠，白板
            register(Deathwarden.MuteDbfId, Deathwarden.MuteId, Deathwarden.ConfigureMute);
            register(Kiljaeden.GrowthEnchantDbfId, Kiljaeden.GrowthEnchantId, Kiljaeden.ConfigureGrowthEnchant);
            // 螃蟹骑士（YOP_031）：「突袭，风怒」都在定义标签里（RUSH、WINDFURY），白板进场。
            // 真实卡表的乘蟹遨游（YOP_031e「本回合风怒」）是纯附魔，这张牌用不上，不登记。
            register(61969, "YOP_031", card => card.Implemented = true);
            // 卡塔图防御者（ULD_208）、八爪巨怪（ULD_177）：定义在自带的卡牌文件里、和卡表一致，联赛没有带指纹的行，挂不了 [LeagueCard]，
            // 照 DRG_056 的做法在这里登记（2026-12-14，恩佐斯的召唤 BE_017t3 发现池的第一类）。
            register(KhartutDefender.DbfId, "ULD_208", KhartutDefender.Configure);
            register(Octosari.DbfId, "ULD_177", Octosari.Configure);
            // 责难（GIL_203）：上游的生效窗口提前了一个阶段（当场 +5、施法者回合结束撤），实战日志（2026-12-14）
            // 给的是「下个回合」才 +5、下个回合结束撤（追踪表问题清单之外）。卡表里没有校正行，照 ULD_208 的做法在这里登记。
            register(Rebuke.RebukeDbfId, "GIL_203", Rebuke.Configure);
            register(Rebuke.EnchantDbfId, "GIL_203e", Rebuke.ConfigureEnchantment);
            // 阿努比萨斯战争使者（ULD_183）和它的附魔阿努比萨斯之力（ULD_183e）、显眼的诱饵（ULD_706）、多彩龙卵（DRG_086）：
            // 定义在自带的卡牌文件里、和卡表一致，联赛没有带指纹的行，挂不了 [LeagueCard]，照 ULD_208 的做法在这里登记
            // （2026-12-14，恩佐斯的召唤池的第二批）。附魔「蛋里有什么？」（DRG_086e）在自带文件里的数值和卡表不一致，
            // 生成器出了校正行，所以在 DRG_086.cs 里走 Corrected = true，不在这里。
            register(AnubisathWarbringer.DbfId, "ULD_183", AnubisathWarbringer.Configure);
            register(54258, "ULD_183e", AnubisathWarbringer.ConfigureEnchant);
            register(BlatantDecoy.DbfId, "ULD_706", BlatantDecoy.Configure);
            register(ChromaticEgg.DbfId, "DRG_086", ChromaticEgg.Configure);
            // 四张「引擎有定义、没有行为」的卡（2026-12-15，重演对账清单）：定义在自带的卡牌文件里、和卡表一致，
            // 联赛没有带指纹的行，挂不了 [LeagueCard]，照 ULD_208 的做法在这里登记。
            // 森然巨化（DRG_315）：牌库随从 +2/+2 且费用 +1（≤10 封顶），附魔 DRG_315e / DRG_315e2；
            // 沉睡者伊瑟拉（LEG_CS3_033）：战吼把五种梦境牌各一张置入手牌（梦境牌已在 Shaladrassil.cs 里配置）；
            // 启迪者伊莉斯（ULD_139）：无重复牌库战吼把复制手牌（从左到右）；集市恶痞（ULD_327）：突袭，
            // 战吼随机把一张另一职业的随从牌置入手牌。
            register(Embiggen.DbfId, "DRG_315", Embiggen.Configure);
            register(Embiggen.StatsEnchantDbfId, Embiggen.StatsEnchantId, Embiggen.ConfigureStatsEnchant);
            register(Embiggen.CostEnchantDbfId, Embiggen.CostEnchantId, Embiggen.ConfigureCostEnchant);
            register(YseraTheDreamer.DbfId, "LEG_CS3_033", YseraTheDreamer.Configure);
            register(EliseTheEnlightened.DbfId, "ULD_139", EliseTheEnlightened.Configure);
            register(BazaarMugger.DbfId, "ULD_327", BazaarMugger.Configure);
            // 四张重演对账清单里的卡（2026-12-19）：定义在自带的卡牌文件里、和卡表一致，联赛没有带指纹的行，
            // 挂不了 [LeagueCard]，照 ULD_208 的做法在这里登记。菲里克·飞刺（DRG_037）：战吼消灭一个随从和
            // 它的全部复制（按名字认，墓地不动）；墓地符文（DRG_302）给随从挂「亡语：召唤两个新复制」的附魔；
            // 土狼头领（ULD_154）：控制奥秘时战吼召唤两只 2/2 土狼（ULD_154t，白板）；硕铠鼠（ULD_258）：你的
            // 回合结束时给手里所有嘲讽随从牌 +2/+2。
            register(FlikSkyshiv.DbfId, "DRG_037", FlikSkyshiv.Configure);
            register(GraveRune.DbfId, "DRG_302", GraveRune.Configure);
            register(GraveRune.EnchantDbfId, "DRG_302e", GraveRune.ConfigureEnchant);
            register(HyenaAlpha.DbfId, "ULD_154", HyenaAlpha.Configure);
            register(HyenaAlpha.HyenaDbfId, "ULD_154t", card => card.Implemented = true);   // 2/2 的土狼，白板
            register(Armagedillo.DbfId, "ULD_258", Armagedillo.Configure);
            register(Armagedillo.EnchantDbfId, "ULD_258e", Armagedillo.ConfigureEnchant);

            // 2026-12-20 负责人牌表批次（owner-lists 六新原型）的三个衍生，Configure 在各自父卡的文件里：
            register(WorgenRoadie.CaseDbfId, "ETC_098t", WorgenRoadie.ConfigureCase);
            register(Framester.FramedDbfId, "MAW_005t", Framester.ConfigureFramed);
            register(ForensicDuster.TaxDbfId, "REV_378e", ForensicDuster.ConfigureTax);

            // 组 A（2026-12-20）的两张按 ULD_208 形态（基础行无联赛指纹，register 登记）：
            register(PlagueOfMurlocs.DbfId, "ULD_172", PlagueOfMurlocs.Configure);
            register(CorruptTheWaters.DbfId, "ULD_291", CorruptTheWaters.Configure);
            register(CorruptTheWaters.HeartPowerDbfId, CorruptTheWaters.HeartPowerId, CorruptTheWaters.ConfigureHeartPower);
            register(CorruptTheWaters.EnchantDbfId, CorruptTheWaters.EnchantId, CorruptTheWaters.ConfigureEnchant);
        }
    }
}
