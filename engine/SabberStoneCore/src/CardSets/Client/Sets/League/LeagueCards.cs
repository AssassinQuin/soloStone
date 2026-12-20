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

            // 联赛自己的卡和衍生。
            register(RitualOfDoom.DbfId, "Story_09_RitualofDoom", RitualOfDoom.Configure);
            register(RitualOfDoom.DemonDbfId, RitualOfDoom.DemonId, card => card.Implemented = true);   // 5/5 恶魔，没有行为
            register(HandOfGuldan.DbfId, "BT_300", HandOfGuldan.Configure);
            register(WingWelding.DbfId, "TTN_463", WingWelding.Configure);
            register(FurnaceFuel.DbfId, "WW_441", FurnaceFuel.Configure);
            // TSC_908 海中向导芬利爵士 2026-12-18 转成标准形式，在自己的文件 Sets/League/TSC_908.cs 里登记。
            register(DominoEffect.DbfId, "MIS_027", DominoEffect.Configure);
            register(ElwynnBoar.DbfId, "SW_075", ElwynnBoar.Configure);
            register(SwordOfAThousandTruths.DbfId, "SW_075t", SwordOfAThousandTruths.Configure);
            register(Fracking.DbfId, "WW_092", Fracking.Configure);
            register(ChamberOfViscidus.DbfId, "WON_103", ChamberOfViscidus.Configure);

            // 德鲁伊（batch-13-druid）：15 张卡和它们的衍生牌。
            register(NewHeights.DbfId, "VAC_949", NewHeights.Configure);
            register(SleepUnderTheStars.DbfId, "VAC_907", SleepUnderTheStars.Configure);
            register(SleepUnderTheStars.CatDbfId, "VAC_907t1", SleepUnderTheStars.ConfigureCat);
            register(SleepUnderTheStars.BearDbfId, "VAC_907t2", SleepUnderTheStars.ConfigureBear);
            register(SleepUnderTheStars.MoonkinDbfId, "VAC_907t3", SleepUnderTheStars.ConfigureMoonkin);
            register(AquaticForm.DbfId, "TSC_654", AquaticForm.Configure);
            register(Overgrowth.DbfId, "BT_130", Overgrowth.Configure);
            register(MoonlitGuidance.DbfId, "DED_002", MoonlitGuidance.Configure);
            register(MoonlitGuidance.PathDbfId, "DED_002e", MoonlitGuidance.ConfigurePath);
            register(Invigorate.DbfId, "WON_014", Invigorate.Configure);
            register(Invigorate.CrystalDbfId, "WON_014s", Invigorate.ConfigureCrystal);
            register(Invigorate.DrawDbfId, "WON_014s2", Invigorate.ConfigureDraw);
            register(MalfurionsGift.DbfId, "GIFT_10", MalfurionsGift.Configure);
            register(SolarEclipse.DbfId, "DMF_058", SolarEclipse.Configure);
            register(SolarEclipse.ChargeDbfId, "DMF_058e", SolarEclipse.ConfigureCharge);
            register(TortollanTraveler.DbfId, "VAC_518", TortollanTraveler.Configure);
            register(TortollanTraveler.TravellingDbfId, "VAC_518e", TortollanTraveler.ConfigureTravelling);
            register(LightningBloom.DbfId, "SCH_427", LightningBloom.Configure);
            register(CaptureColdtoothMine.DbfId, "AV_295", CaptureColdtoothMine.Configure);
            register(CaptureColdtoothMine.LowestDbfId, "AV_295a", CaptureColdtoothMine.ConfigureLowest);
            register(CaptureColdtoothMine.HighestDbfId, "AV_295b", CaptureColdtoothMine.ConfigureHighest);
            register(Moonbeam.DbfId, "TID_001", Moonbeam.Configure);
            register(LifebindersGift.DbfId, "TTN_955", LifebindersGift.Configure);
            register(LifebindersGift.BloomDbfId, "TTN_955A", LifebindersGift.ConfigureBloom);
            register(LifebindersGift.GrowthDbfId, "TTN_955B", LifebindersGift.ConfigureGrowth);
            register(LifebindersGift.GrowthEnchantDbfId, "TTN_955Be", LifebindersGift.ConfigureGrowthEnchant);
            register(MistahVistah.DbfId, "VAC_519", MistahVistah.Configure);
            register(MistahVistah.VistaDbfId, "VAC_519t3", MistahVistah.ConfigureVista);
            register(Rheastrasza.DbfId, "WW_824", Rheastrasza.Configure);
            register(Rheastrasza.NestDbfId, "WW_824t", Rheastrasza.ConfigureNest);
            register(Rheastrasza.HatchedDbfId, "WW_824e", Rheastrasza.ConfigureHatched);
            // 战士（第 1 批）。
            register(Aftershocks.DbfId, "DEEP_010", Aftershocks.Configure);
            register(ShieldShatter.DbfId, "AV_108", ShieldShatter.Configure);
            register(FromTheDepths.DbfId, "TSC_940", FromTheDepths.Configure);
            register(FromTheDepths.EnchantDbfId, FromTheDepths.EnchantId, FromTheDepths.ConfigureEnchant);
            register(AllYouCanEat.DbfId, "VAC_528", AllYouCanEat.Configure);
            register(QualityAssurance.DbfId, "TOY_605", QualityAssurance.Configure);
            register(DeepminerBrann.DbfId, "DEEP_020", DeepminerBrann.Configure);
            register(DeepminerBrann.EnchantDbfId, DeepminerBrann.EnchantId, DeepminerBrann.ConfigureEnchant);
            register(HammTheHungry.DbfId, "VAC_340", HammTheHungry.Configure);
            register(HammTheHungry.EnchantDbfId, HammTheHungry.EnchantId, HammTheHungry.ConfigureEnchant);
            register(StoneskinArmorer.DbfId, "TTN_469", StoneskinArmorer.Configure);
            register(IcebloodGarrison.DbfId, "AV_660", IcebloodGarrison.Configure);
            register(Bladestorm.DbfId, "BT_117", Bladestorm.Configure);
            register(BulwarkOfAzzinoth.DbfId, "BT_781", BulwarkOfAzzinoth.Configure);
            register(SafetyGoggles.DbfId, "TOY_907", SafetyGoggles.Configure);
            register(GarroshsGift.DbfId, "GIFT_07", GarroshsGift.Configure);
            register(RiskySkipper.DbfId, "YOD_022", RiskySkipper.Configure);
            register(BoombossThogrun.DbfId, "WW_372", BoombossThogrun.Configure);
            register(BoombossThogrun.TntDbfId, BoombossThogrun.TntId, BoombossThogrun.ConfigureTnt);
            // 牧师（第 1 批）。任务线 SW_433 没有登记：引擎按 QUEST 标签认任务，卡表给任务线的是 QUESTLINE 标签，
            // 定义里没有前者，登记了也装不进秘密区（见 LeaguePriest1Proof 的说明）。
            register(RaiseDead.DbfId, "SCH_514", RaiseDead.Configure);
            register(PendantOfEarth.DbfId, "DEEP_026", PendantOfEarth.Configure);
            register(MindSear.DbfId, "NX2_019", MindSear.Configure);
            register(VoidtouchedAttendant.DbfId, "SW_446", VoidtouchedAttendant.Configure);
            register(DarkbishopBenedictus.DbfId, "SW_448", DarkbishopBenedictus.Configure);
            register(PapercraftAngel.DbfId, "TOY_381", PapercraftAngel.Configure);
            register(Acupuncture.DbfId, "VAC_419", Acupuncture.Configure);
            register(ShadowclothNeedle.DbfId, "SW_012", ShadowclothNeedle.Configure);
            register(TwilightDeceptor.DbfId, "SW_444", TwilightDeceptor.Configure);
            register(Deafen.DbfId, "JAM_022", Deafen.Configure);
            register(Illuminate.DbfId, "TSC_210", Illuminate.Configure);
            register(ShatteredReflections.DbfId, "DEEP_025", ShatteredReflections.Configure);
            register(ShardOfTheNaaru.DbfId, "SW_441", ShardOfTheNaaru.Configure);
            register(ThriveInTheShadows.DbfId, "LEG_CS3_028", ThriveInTheShadows.Configure);
            register(RestInPeace.DbfId, "VAC_457", RestInPeace.Configure);
            register(LoveEverlasting.DbfId, "ETC_335", LoveEverlasting.Configure);
            register(LoveEverlasting.EnchantDbfId, LoveEverlasting.EnchantmentId, LoveEverlasting.ConfigureEnchantment);
            // 圣骑士（第 14 批）和它们的衍生牌。
            register(LordBarov.DbfId, "SCH_526", LordBarov.Configure);
            register(GiftOfLuminance.DbfId, "SCH_302", GiftOfLuminance.Configure);
            register(CrusaderAura.DbfId, "LEG_TTN_908", CrusaderAura.Configure);
            register(Showdown.DbfId, "WW_051", Showdown.Configure);
            register(Showdown.OutlawDbfId, Showdown.OutlawId, card => card.Implemented = true);   // 3/3 歹徒，没有行为
            register(PrismaticBeam.DbfId, "WW_336", PrismaticBeam.Configure);
            register(Lightray.DbfId, "TID_077", Lightray.Configure);
            register(Myrmidon.DbfId, "TID_098", Myrmidon.Configure);
            register(RadarDetector.DbfId, "TSC_079", RadarDetector.Configure);
            register(SunsapperLynessa.DbfId, "VAC_507", SunsapperLynessa.Configure);
            register(KnightOfAnointment.DbfId, "BAR_873", KnightOfAnointment.Configure);
            register(StonehearthVindicator.DbfId, "AV_343", StonehearthVindicator.Configure);
            register(BusyBot.DbfId, "WORK_002", BusyBot.Configure);
            register(DivineBrew.DbfId, "VAC_916", DivineBrew.Configure);
            register(DivineBrew.SecondDbfId, DivineBrew.SecondId, DivineBrew.ConfigureSecond);
            register(DivineBrew.LastDbfId, DivineBrew.LastId, DivineBrew.ConfigureLast);
            register(SpiritOfTheBadlands.DbfId, "WW_337", SpiritOfTheBadlands.Configure);
            register(SpiritOfTheBadlands.MirageDbfId, SpiritOfTheBadlands.MirageId, SpiritOfTheBadlands.ConfigureMirage);
            register(SwordOfTheFallen.DbfId, "BAR_875", SwordOfTheFallen.Configure);
            register(OhMyYogg.DbfId, "DMF_236", OhMyYogg.Configure);
            register(Funkfin.DbfId, "ETC_337", Funkfin.Configure);
            register(SanguineSoldier.DbfId, "RLK_921", SanguineSoldier.Configure);
            register(BloodMatriarchLiadrin.DbfId, "RLK_924", BloodMatriarchLiadrin.Configure);
            register(TrinketArtist.DbfId, "TOY_882", TrinketArtist.Configure);
            register(HiHoSilverwing.DbfId, "WW_344", HiHoSilverwing.Configure);
            // —— 04 中立（第 1 批）——
            register(TheotarTheMadDuke.DbfId, "REV_238", TheotarTheMadDuke.Configure);
            register(BobTheBartender.DbfId, "BG31_BOB", BobTheBartender.Configure);
            register(117724, "BG31_BOBt", BobTheBartender.ConfigureFreeze);
            register(117725, "BG31_BOBt2", BobTheBartender.ConfigureRecruit);
            register(117726, "BG31_BOBt3", BobTheBartender.ConfigureRefresh);
            register(117727, "BG31_BOBt4", BobTheBartender.ConfigureTriple);
            register(MarinTheManager.DbfId, "VAC_702", MarinTheManager.Configure);
            register(114400, "VAC_702t", MarinTheManager.ConfigureCrown);
            register(114402, "VAC_702t2", MarinTheManager.ConfigureGoblet);
            register(114403, "VAC_702t3", MarinTheManager.ConfigureWand);
            register(114404, "VAC_702t4", MarinTheManager.ConfigureKobold);
            register(MiracleSalesman.DbfId, "WW_331", MiracleSalesman.Configure);
            register(100102, "WW_331t", MiracleSalesman.ConfigureSnakeOil);
            register(FrenziedFelwing.DbfId, "YOD_032", FrenziedFelwing.Configure);
            register(FarWatchPost.DbfId, "BAR_074", FarWatchPost.Configure);
            register(65555, "BAR_074e", FarWatchPost.ConfigureTax);
            register(LorekeeperPolkelt.DbfId, "SCH_428", LorekeeperPolkelt.Configure);
            register(SpeakerStomper.DbfId, "JAM_034", SpeakerStomper.Configure);
            register(95406, "JAM_034e", card => EnemySpellTax.ConfigureTax(card, 2));
            register(ParachuteBrigand.DbfId, "DRG_056", ParachuteBrigand.Configure);
            register(TreasureDistributor.DbfId, "TOY_518", TreasureDistributor.Configure);
            register(107190, "TOY_518e", TreasureDistributor.ConfigureBuff);
            register(CultNeophyte.DbfId, "SCH_713", CultNeophyte.Configure);
            register(AnimatedBroomstick.DbfId, "SCH_311", AnimatedBroomstick.Configure);
            register(HozenRoughhouser.DbfId, "VAC_938", HozenRoughhouser.Configure);
            register(107182, "VAC_938e", HozenRoughhouser.ConfigureBuff);
            register(Hysteria.DbfId, "YOP_006", Hysteria.Configure);
            register(SoulSeeker.DbfId, "MAW_004", SoulSeeker.Configure);
            register(MaskedReveler.DbfId, "REV_015", MaskedReveler.Configure);
            register(79564, "REV_015t", MaskedReveler.ConfigureCopy);
            register(SleepyResident.DbfId, "VAC_406", SleepyResident.Configure);
            register(MutanusTheDevourer.DbfId, "WC_030", MutanusTheDevourer.Configure);
            register(63401, "WC_030e", MutanusTheDevourer.ConfigureStats);
            register(Mistake.DbfId, "NX2_050", Mistake.Configure);

            // 中立（batch-05 neutral-2）：20 张卡和它们的衍生牌。
            register(SpammyArcanist.DbfId, "AV_222", SpammyArcanist.Configure);
            register(AshenElemental.DbfId, "REV_960", AshenElemental.Configure);
            register(DevolvingMissiles.DbfId, "SCH_235", DevolvingMissiles.Configure);
            register(FrequencyOscillator.DbfId, "ETC_106", FrequencyOscillator.Configure);
            register(InstrumentTech.DbfId, "ETC_418", InstrumentTech.Configure);
            register(SecurityAutomaton.DbfId, "TSC_928", SecurityAutomaton.Configure);
            register(SecurityAutomaton.BuffDbfId, "TSC_928e", SecurityAutomaton.ConfigureBuff);
            register(DroneDeconstructor.DbfId, "TTN_860", DroneDeconstructor.Configure);
            for (int i = 0; i < DroneDeconstructor.Sparkbots.Length; i++)
                register(DroneDeconstructor.SparkbotDbfIds[i], DroneDeconstructor.Sparkbots[i],
                    card => card.Implemented = true);   // 1/1 磁力火花机器人，额外效果（关键词）在定义里
            register(SmotheringStarfish.DbfId, "TSC_926", SmotheringStarfish.Configure);
            register(TimelineAccelerator.DbfId, "WON_139", TimelineAccelerator.Configure);
            register(CardGrader.DbfId, "TOY_054", CardGrader.Configure);
            register(TidepoolPupil.DbfId, "VAC_304", TidepoolPupil.Configure);
            register(Steamcleaner.DbfId, "REV_946", Steamcleaner.Configure);
            register(EtherealAugmerchant.DbfId, "BT_724", EtherealAugmerchant.Configure);
            register(EtherealAugmerchant.BuffDbfId, "BT_724e", EtherealAugmerchant.ConfigureBuff);
            register(PotionOfIllusion.DbfId, "SCH_352", PotionOfIllusion.Configure);
            register(PotionOfIllusion.StatBuffDbfId, "SCH_352e", PotionOfIllusion.ConfigureBuff);
            register(PotionOfIllusion.CostBuffDbfId, "SCH_352e2", PotionOfIllusion.ConfigureCostBuff);
            register(BoompistolBully.DbfId, "YOD_033", BoompistolBully.Configure);
            register(Gorgonzormu.DbfId, "VAC_955", Gorgonzormu.Configure);
            register(Gorgonzormu.CheeseDbfId, "VAC_955t", Gorgonzormu.ConfigureCheese);
            register(ClumsySteward.DbfId, "WORK_040", ClumsySteward.Configure);
            register(TrapdoorSpider.DbfId, "WW_300", TrapdoorSpider.Configure);
            register(YoggsaronMasterOfFate.DbfId, "DMF_004", YoggsaronMasterOfFate.Configure);
            register(MagathaBaneOfMusic.DbfId, "JAM_036", MagathaBaneOfMusic.Configure);
            // 潜行者这一批（batch-11-rogue）。死亡之影（ULD_286）不在这一批里：它的联赛行为另一路已经做了，不在这里重复登记。
            register(ShadowOfDemise.DbfId, "RLK_567", ShadowOfDemise.Configure);
            register(GoneFishin.DbfId, "TSC_916", GoneFishin.Configure);
            register(BlackwaterCutlass.DbfId, "DED_004", BlackwaterCutlass.Configure);
            register(QuickPick.DbfId, "DEEP_014", QuickPick.Configure);
            register(Swindle.DbfId, "DMF_515", Swindle.Configure);
            register(GhostlyStrike.DbfId, "RLK_573", GhostlyStrike.Configure);
            register(Breakdance.DbfId, "ETC_076", Breakdance.Configure);
            register(Breakdance.DancerDbfId, Breakdance.DancerId, card => card.Implemented = true);   // 1/1 突袭的舞者，没有行为
            register(DigForTreasure.DbfId, "TOY_510", DigForTreasure.Configure);
            register(EverythingMustGo.DbfId, "TOY_519", EverythingMustGo.Configure);
            register(PrizePlunderer.DbfId, "DMF_519", PrizePlunderer.Configure);
            register(OhManager.DbfId, "VAC_460", OhManager.Configure);
            register(GearShift.DbfId, "TTN_922", GearShift.Configure);
            register(SerratedBoneSpike.DbfId, "REV_939", SerratedBoneSpike.Configure);
            register(SerratedBoneSpike.SerratedDbfId, "REV_939e", SerratedBoneSpike.ConfigureSerrated);
            register(TarSlick.DbfId, "TTN_726", TarSlick.Configure);
            register(TarSlick.OilyDbfId, "TTN_726e", TarSlick.ConfigureOily);
            register(Shattershambler.DbfId, "TID_078", Shattershambler.Configure);
            register(Shattershambler.ShamblesDbfId, "TID_078e", Shattershambler.ConfigureShambles);
            register(ScourgeIllusionist.DbfId, "RLK_217", ScourgeIllusionist.Configure);
            register(SketchyInformation.DbfId, "SW_405", SketchyInformation.Configure);
            register(SavoryDeviateDelight.DbfId, "WC_017", SavoryDeviateDelight.Configure);
            register(SI7Extortion.DbfId, "SW_412", SI7Extortion.Configure);
            register(SecretPassage.DbfId, "SCH_305", SecretPassage.Configure);
            register(FieldContact.DbfId, "BAR_317", FieldContact.Configure);
            register(ScribblingStenographer.DbfId, "MAW_020", ScribblingStenographer.Configure);
            register(MetalDetector.DbfId, "VAC_330", MetalDetector.Configure);
            register(KnickknackShack.DbfId, "VAC_334", KnickknackShack.Configure);
            register(ShroudOfConcealment.DbfId, "WC_016", ShroudOfConcealment.Configure);
            register(ShroudOfConcealment.WatchDbfId, "WC_016e", ShroudOfConcealment.ConfigureWatch);
            register(ShroudOfConcealment.StealthDbfId, "WC_016e2", ShroudOfConcealment.ConfigureStealth);

            // 牧师（第 2 批）。怀旧版暗言术：毁没有上游行为，照 CORE_EX1_197 的写法登记。
            register(PalmReading.DbfId, "DMF_187", PalmReading.Configure);
            register(HarvesterOfEnvy.DbfId, "REV_011", HarvesterOfEnvy.Configure);
            register(MysteriousVisitor.DbfId, "REV_246", MysteriousVisitor.Configure);
            register(IdentityTheft.DbfId, "REV_253", IdentityTheft.Configure);
            register(ChillinVoljin.DbfId, "VAC_957", ChillinVoljin.Configure);
            register(116212, "VAC_957e", ChillinVoljin.ConfigureSwapEnchantment);
            register(CathedralOfAtonement.DbfId, "REV_290", CathedralOfAtonement.Configure);
            register(82312, "REV_290e", CathedralOfAtonement.ConfigureBuff);
            register(BrainMasseuse.DbfId, "VAC_512", BrainMasseuse.Configure);
            register(ShipsChirurgeon.DbfId, "WON_065", ShipsChirurgeon.Configure);
            register(102836, "WON_065e", ShipsChirurgeon.ConfigureBuff);
            register(ShadowWordDevour.DbfId, "AV_324", ShadowWordDevour.Configure);
            register(76050, "AV_324e2", ShadowWordDevour.ConfigureSuperior);
            register(76057, "AV_324e3", ShadowWordDevour.ConfigureInferior);
            register(DefiasLeper.DbfId, "DED_513", DefiasLeper.Configure);
            register(FleshGiant.DbfId, "SCH_140", FleshGiant.Configure);
            register(Whirlpool.DbfId, "TSC_209", Whirlpool.Configure);
            register(ShadowWordRuinLeague.DbfId, "EX1_197", ShadowWordRuinLeague.Configure);
            register(FunnelCake.DbfId, "JAM_025", FunnelCake.Configure);
            register(PipThePotent.DbfId, "WW_394", PipThePotent.Configure);
            register(SisterSvalna.DbfId, "RLK_816", SisterSvalna.Configure);
            register(SisterSvalna.VisionDbfId, SisterSvalna.VisionId, SisterSvalna.ConfigureVision);

            // 法师（第 15 批）和它们的衍生牌。SW_108 的行为和 CORE_SW_108 同一份上游脚本（传承之火已在 CORE 登记）。
            register(VardenDawngrasp.DbfId, "BAR_748", VardenDawngrasp.Configure);
            register(HiddenObjects.DbfId, "TOY_037", HiddenObjects.Configure);
            register(Rewind.DbfId, "ETC_532", Rewind.Configure);
            register(JainasGift.DbfId, "GIFT_02", JainasGift.Configure);
            register(BuyOneGetOneFreeze.DbfId, "MIS_302", BuyOneGetOneFreeze.Configure);
            register(VastWisdom.DbfId, "RLK_546", VastWisdom.Configure);
            register(PrismaticElemental.DbfId, "RLK_547", PrismaticElemental.Configure);
            register(64430, "SW_108", Sets.FirstFlame.Configure);
            register(WisdomOfNorgannon.DbfId, "TTN_085", WisdomOfNorgannon.Configure);
            register(InquisitiveCreation.DbfId, "TTN_478", InquisitiveCreation.Configure);
            register(GoWithTheFlow.DbfId, "VAC_428", GoWithTheFlow.Configure);
            register(GoWithTheFlow.EnchantmentDbfId, "VAC_428e", GoWithTheFlow.ConfigureEnchantment);
            register(TidePools.DbfId, "VAC_522", TidePools.Configure);
            register(GreySageParrot.DbfId, "DED_515", GreySageParrot.Configure);
            register(Wildfire.DbfId, "BAR_546", Wildfire.Configure);
            register(Wildfire.EnchantmentDbfId, "BAR_546e", Wildfire.ConfigureEnchantment);
            register(Evocation.DbfId, "BT_006", Evocation.Configure);
            register(FontOfPower.DbfId, "BT_021", FontOfPower.Configure);
            register(CostumedSinger.DbfId, "JAM_001", CostumedSinger.Configure);
            register(FireSale.DbfId, "SW_107", FireSale.Configure);
            register(PuzzlemasterKhadgar.DbfId, "TOY_373", PuzzlemasterKhadgar.Configure);
            register(PuzzlemasterKhadgar.WisdomballDbfId, "TOY_373t", PuzzlemasterKhadgar.ConfigureWisdomball);
            register(GalacticProjectionOrb.DbfId, "TOY_378", GalacticProjectionOrb.Configure);
            register(CommanderSivara.DbfId, "TSC_087", CommanderSivara.Configure);
            register(SeabreezeChalice.DbfId, "VAC_520", SeabreezeChalice.Configure);
            register(SeabreezeChalice.SecondDbfId, "VAC_520t", SeabreezeChalice.Configure);
            register(SeabreezeChalice.LastDbfId, "VAC_520t2", SeabreezeChalice.Configure);
            register(KingTide.DbfId, "VAC_524", KingTide.Configure);
            register(KingTide.HandEnchantmentDbfId, "VAC_524e", KingTide.ConfigureHandEnchantment);
            register(KingTide.OpponentHandEnchantmentDbfId, "VAC_524e2", KingTide.ConfigureOpponentHandEnchantment);
            register(RisingWaves.DbfId, "VAC_953", RisingWaves.Configure);
            register(PortalmancerSkyla.DbfId, "WORK_063", PortalmancerSkyla.Configure);
            register(TaethelanBloodwatcher.DbfId, "WW_430", TaethelanBloodwatcher.Configure);
            register(Ignite.DbfId, "SW_110", Ignite.Configure);

            // 战士（第 2 批）。
            register(BloodsailDeckhand.DbfId, "CS3_008", BloodsailDeckhand.Configure);
            register(BloodsailDeckhand.EnchantDbfId, BloodsailDeckhand.EnchantId, BloodsailDeckhand.ConfigureEnchant);
            register(RoaringApplause.DbfId, "ETC_372", RoaringApplause.Configure);
            register(CorsairCache.DbfId, "BT_124", CorsairCache.Configure);
            register(CorsairCache.EnchantDbfId, CorsairCache.EnchantId, CorsairCache.ConfigureEnchant);
            register(CallToTheStand.DbfId, "MAW_027", CallToTheStand.Configure);
            register(SnowedIn.DbfId, "AV_322", SnowedIn.Configure);
            register(AnimaExtractor.DbfId, "REV_332", AnimaExtractor.Configure);
            register(AnimaExtractor.EnchantDbfId, AnimaExtractor.EnchantId, AnimaExtractor.ConfigureEnchant);
            register(Provoke.DbfId, "SW_023", Provoke.Configure);
            register(FrozenBuckler.DbfId, "AV_109", FrozenBuckler.Configure);
            register(HarborScamp.DbfId, "SW_029", HarborScamp.Configure);
            register(OdynPrimeDesignate.DbfId, "TTN_811", OdynPrimeDesignate.Configure);
            register(OdynPrimeDesignate.EnchantDbfId, OdynPrimeDesignate.EnchantId, OdynPrimeDesignate.ConfigureEnchant);
            register(BackstageBouncer.DbfId, "JAM_014", BackstageBouncer.Configure);
            register(JamSession.DbfId, "JAM_013", JamSession.Configure);
            register(JamSession.EnchantDbfId, JamSession.EnchantId, JamSession.ConfigureEnchant);
            register(Rokara.DbfId, "BAR_847", Rokara.Configure);
            register(Rokara.EnchantDbfId, Rokara.EnchantId, Rokara.ConfigureEnchant);
            register(BlackrockNRoll.DbfId, "ETC_417", BlackrockNRoll.Configure);
            register(BlackrockNRoll.EnchantDbfId, BlackrockNRoll.EnchantId, BlackrockNRoll.ConfigureEnchant);
            // —— 术士（batch-12-warlock）：26 张卡和它们的衍生牌。清单里的 DRG_204 暗黑天穹、
            // ULD_717 火焰瘟疫本分支不登记：M3 第一批在 main 的 Sets/DRG/DragonsCards.cs、
            // Sets/ULDUM/UldumCards.cs 里各有一份登记（DarkSkies.cs、PlagueOfFlames.cs 是真行为，
            // 不是上游 Gen 文件里的空 TODO 桩）；同一个 dbfId 只能登记一次，这里再登记会在合并后
            // 把整张卡表炸掉（DRG_056 的坑，见 docs/PITFALLS.md）。所以在这次合并落地之前，
            // 本分支单独跑对局时这两张卡还没有行为。
            register(HealthDrink.DbfId, "VAC_951", HealthDrink.Configure);
            register(HealthDrink.TwoDrinksDbfId, "VAC_951t", HealthDrink.Configure);
            register(HealthDrink.LastDrinkDbfId, "VAC_951t2", HealthDrink.Configure);
            register(RinOrchestratorOfDoom.DbfId, "ETC_071", RinOrchestratorOfDoom.Configure);
            register(SymphonyOfSins.DbfId, "ETC_085", SymphonyOfSins.Configure);
            register(MovementOfEnvy.DbfId, "ETC_085t", MovementOfEnvy.Configure);
            register(MovementOfPride.DbfId, "ETC_085t2", MovementOfPride.Configure);
            register(MovementOfWrath.DbfId, "ETC_085t3", MovementOfWrath.Configure);
            register(MovementOfGluttony.DbfId, "ETC_085t4", MovementOfGluttony.Configure);
            register(MovementOfDesire.DbfId, "ETC_085t6", MovementOfDesire.Configure);
            register(MovementOfGreed.DbfId, "ETC_085t7", MovementOfGreed.Configure);
            register(MovementOfSloth.DbfId, "ETC_085t8", MovementOfSloth.Configure);
            register(BoredDoomlord.DbfId, "ETC_t8t", BoredDoomlord.Configure);
            register(SinphonicEnchant.DbfId, "ETC_085e", SinphonicEnchant.Configure);
            register(EndlessAppetiteEnchant.DbfId, "ETC_085e2", EndlessAppetiteEnchant.Configure);
            register(PopgarThePutrid.DbfId, "WW_091", PopgarThePutrid.Configure);
            register(BarrelOfSludge.DbfId, "WW_044t", BarrelOfSludge.Configure);
            register(GrimoireOfSacrifice.DbfId, "BAR_910", GrimoireOfSacrifice.Configure);
            register(AltarOfFire.DbfId, "BAR_913", AltarOfFire.Configure);
            register(ChaoticConsumption.DbfId, "TTN_932", ChaoticConsumption.Configure);
            register(FelstringHarp.DbfId, "ETC_084", FelstringHarp.Configure);
            register(DemonicStudies.DbfId, "SCH_158", DemonicStudies.Configure);
            register(DemonicStudies.AuraDbfId, "SCH_158e", DemonicStudies.ConfigureAura);
            register(DemonicStudies.ReduceDbfId, "SCH_158e2", DemonicStudies.ConfigureReduce);
            register(FullBlownEvil.DbfId, "AV_285", FullBlownEvil.Configure);
            register(MortalEradication.DbfId, "TTN_460", MortalEradication.Configure);
            register(FelsoulJailer.DbfId, "CS3_003", FelsoulJailer.Configure);
            register(Reverberations.DbfId, "JAM_031", Reverberations.Configure);
            register(ReverbEcho.DbfId, "JAM_031e", ReverbEcho.Configure);
            register(Felosophy.DbfId, "SCH_702", Felosophy.Configure);
            register(Felosophy.BuffDbfId, "SCH_702e", FelosophyBuff.Configure);
            register(GuldaNsGift.DbfId, "GIFT_11", GuldaNsGift.Configure);
            register(ElementiumGeode.DbfId, "DEEP_030", ElementiumGeode.Configure);
            register(Soulfreeze.DbfId, "DEEP_032", Soulfreeze.Configure);
            register(MassProduction.DbfId, "MIS_707", MassProduction.Configure);
            register(DarkKhanDrathir.DbfId, "RLK_539", DarkKhanDrathir.Configure);
            register(TheDemonSeed.DbfId, "SW_091", TheDemonSeed.Configure);
            register(TheDemonSeed.StepTwoDbfId, "SW_091t", TheDemonSeed.ConfigureStepTwo);
            register(TheDemonSeed.StepThreeDbfId, "SW_091t3", TheDemonSeed.ConfigureStepThree);
            register(TheDemonSeed.TamsinDbfId, "SW_091t4", TheDemonSeed.ConfigureTamsin);
            register(TheDemonSeed.RedirectDbfId, "SW_091t5", TheDemonSeed.ConfigureRedirect);
            register(ImprisonedHorror.DbfId, "TTN_462", ImprisonedHorror.Configure);
            register(Backfire.DbfId, "YOP_033", Backfire.Configure);
            register(ScourgeSupplies.DbfId, "RLK_533", ScourgeSupplies.Configure);
            register(EntitledCustomer.DbfId, "SW_089", EntitledCustomer.Configure);
            register(TableFlip.DbfId, "TOY_883", TableFlip.Configure);
            register(ImployeeOfTheMonth.DbfId, "WORK_009", ImployeeOfTheMonth.Configure);
            // 死亡骑士这一批（batch-18-deathknight）。残骸相关的卡在对局里要 EnableCorpses = true 才有残骸。
            register(ColdFeet.DbfId, "JAM_006", ColdFeet.Configure);
            register(ColdFeet.EnchantDbfId, "JAM_006e", ColdFeet.ConfigureEnchant);
            register(MiningCasualties.DbfId, "DEEP_017", MiningCasualties.Configure);
            register(MiningCasualties.EnchantDbfId, "DEEP_017e", MiningCasualties.ConfigureEnchant);
            register(MiningCasualties.RecruitDbfId, MiningCasualties.RecruitId, MiningCasualties.ConfigureRecruit);   // 白银之手新兵，白板
            // HERO_11bpt（食尸鬼）、HERO_11bp（英雄技能）、HERO_11（英雄）引擎里已有登记
            // （ClassHeroes、TowerofGhouls），这里不重复登记。
            register(Patchwerk.DbfId, "LEG_RLK_071", Patchwerk.Configure);
            register(ThreadsOfDespair.DbfId, "TOY_826", ThreadsOfDespair.Configure);
            register(ThreadsOfDespair.EnchantDbfId, "TOY_826e", ThreadsOfDespair.ConfigureEnchant);
            register(Runeforging.DbfId, "LEG_RLK_715", Runeforging.Configure);
            register(VampiricBlood.DbfId, "RLK_051", VampiricBlood.Configure);
            register(VampiricBlood.EnchantDbfId, "RLK_051e", VampiricBlood.ConfigureEnchant);
            register(ConstructQuarter.DbfId, "NX2_036", ConstructQuarter.Configure);
            register(ConstructQuarter.TokenDbfId, "NX2_036t", ConstructQuarter.ConfigureToken);   // 突袭亡灵，白板
            register(Buttons.DbfId, "VAC_437", Buttons.Configure);
            register(Obliterate.DbfId, "LEG_RLK_125", Obliterate.Configure);
            register(DeathbringerSaurfang.DbfId, "LEG_RLK_082", DeathbringerSaurfang.Configure);
            register(PlagueStrike.DbfId, "RLK_018", PlagueStrike.Configure);
            register(PlagueStrike.TokenDbfId, "RLK_018t", PlagueStrike.ConfigureToken);   // 突袭僵尸，白板
            register(CorpseExplosion.DbfId, "RLK_035", CorpseExplosion.Configure);
            register(BoneBreaker.DbfId, "RLK_516", BoneBreaker.Configure);
            register(AlexandrosMograine.DbfId, "RLK_706", AlexandrosMograine.Configure);
            register(BloodBoil.DbfId, "RLK_730", BloodBoil.Configure);
            register(BloodBoil.EnchantDbfId, "RLK_730e", BloodBoil.ConfigureEnchant);
            register(Soulstealer.DbfId, "RLK_741", Soulstealer.Configure);
            register(RainbowSeamstress.DbfId, "TOY_823", RainbowSeamstress.Configure);
            register(Helya.DbfId, "TTN_850", Helya.Configure);
            register(Helya.EnchantDbfId, "TTN_850e1", Helya.ConfigureEnchant);
            register(Plagues.BloodDbfId, "TTN_450t", Plagues.ConfigureBlood);
            register(Plagues.UnholyDbfId, "TTN_450t2", Plagues.ConfigureUnholy);
            register(Plagues.FrostDbfId, "TTN_450t3", Plagues.ConfigureFrost);
            register(Plagues.FrostEnchantDbfId, "TTN_450e", Plagues.ConfigureFrostEnchant);
            register(Plagues.GhoulDbfId, "ICC_900t", Plagues.ConfigureGhoul);   // 2/2 亡灵食尸鬼，白板
            register(DreadhoundHandler.DbfId, "VAC_514", DreadhoundHandler.Configure);
            register(DreadhoundHandler.TokenDbfId, "VAC_514t", DreadhoundHandler.ConfigureToken);   // 复生恐惧猎犬，白板
            register(ReskaThePitBoss.DbfId, "WW_373", ReskaThePitBoss.Configure);
            register(RunesOfDarkness.DbfId, "YOG_511", RunesOfDarkness.Configure);
            register(RunesOfDarkness.EnchantDbfId, "YOG_511e", RunesOfDarkness.ConfigureEnchant);
            // 萨满（第 3 批）。临时牌近似成正牌（ThrallsGift 的说明里写了）；麦芽岩浆的三杯是三张登记。
            register(MaltedMagma.DbfId, "VAC_323", MaltedMagma.Configure);
            register(MaltedMagma.NextDbfId, "VAC_323t", MaltedMagma.ConfigureNext);
            register(MaltedMagma.LastDbfId, "VAC_323t2", MaltedMagma.ConfigureLast);
            register(BrilliantMacaw.DbfId, BrilliantMacaw.Id, BrilliantMacaw.Configure);
            register(ColdStorage.DbfId, "NX2_009", ColdStorage.Configure);
            register(BakingSodaVolcano.DbfId, "TOY_500", BakingSodaVolcano.Configure);
            register(SnowfallGuardian.DbfId, "AV_255", SnowfallGuardian.Configure);
            register(ThrallsGift.DbfId, "GIFT_06", ThrallsGift.Configure);
            register(ThrallsGift.CoreDbfId, "CORE_GIFT_06", ThrallsGift.ConfigureCore);
            register(BolnerHammerbeak.DbfId, "SW_115", BolnerHammerbeak.Configure);
            register(PrimalDungeoneer.DbfId, "WC_005", PrimalDungeoneer.Configure);
            register(Turbulus.DbfId, "WORK_013", Turbulus.Configure);
            register(DoctorHollidae.DbfId, "WW_010", DoctorHollidae.Configure);
            register(StaffOfTheNineFrogs.DbfId, StaffOfTheNineFrogs.Id, StaffOfTheNineFrogs.Configure);
            register(StaffOfTheNineFrogs.FrogDbfId, StaffOfTheNineFrogs.FrogId, NineFrogsFrog.Configure);
            register(PebblyPage.DbfId, "WON_090", PebblyPage.Configure);
            register(PebblyPage.EnchantDbfId, PebblyPage.EnchantId, Pebbled.Configure);
            register(Windchill.DbfId, "AV_266", Windchill.Configure);
            register(LeagueWindfury.DbfId, LeagueWindfury.Id, LeagueWindfury.Configure);
            register(LeagueRockbiter.DbfId, LeagueRockbiter.Id, LeagueRockbiter.Configure);
            register(Triangulate.DbfId, "GDB_451", Triangulate.Configure);
            register(AuctionhouseGavel.DbfId, "SW_025", AuctionhouseGavel.Configure);
            register(FairyTaleForest.DbfId, "TOY_507", FairyTaleForest.Configure);
            register(ScaldingGeyser.DbfId, "TSC_637", ScaldingGeyser.Configure);
            register(WalkingMountain.DbfId, "WW_382", WalkingMountain.Configure);
            register(VividSpores.DbfId, "BT_101", VividSpores.Configure);
            register(VividSpores.EnchantDbfId, VividSpores.EnchantId, Glowcapped.Configure);
            register(CriminalLineup.DbfId, CriminalLineup.Id, CriminalLineup.Configure);
            register(Overdraft.DbfId, Overdraft.Id, Overdraft.Configure);
            register(JazzBass.DbfId, "ETC_813", JazzBass.Configure);
            register(JazzBass.EnchantDbfId, JazzBass.EnchantId, ElectricSlide.Configure);
            register(Nebula.DbfId, "GDB_479", Nebula.Configure);
            register(InvestmentOpportunity.DbfId, "SW_095", InvestmentOpportunity.Configure);
            register(WishUponAStar.DbfId, "TOY_877", WishUponAStar.Configure);
            register(EyeOfTheStorm.DbfId, "YOD_041", EyeOfTheStorm.Configure);
            register(EyeOfTheStorm.TokenDbfId, Stormblocker.Id, Stormblocker.Configure);

            // 恶魔猎手（第 16 批）。MAW_014（公诉人梅尔特拉尼克斯）缺引擎级的“整手牌限制出牌”机制，跳过。
            register(ManaBurn.DbfId, "BT_753", ManaBurn.Configure);
            register(ManaBurn.EnchantDbfId, ManaBurn.EnchantId, ManaBurn.ConfigureEnchant);
            register(DisposeOfEvidence.DbfId, "REV_507", DisposeOfEvidence.Configure);
            register(DisposeOfEvidence.EnchantDbfId, DisposeOfEvidence.EnchantId, DisposeOfEvidence.ConfigureEnchant);
            register(FeastOfSouls.DbfId, "BT_427", FeastOfSouls.Configure);
            register(IreboundBrute.DbfId, "SW_037", IreboundBrute.Configure);
            register(FinalShowdown.Stage1DbfId, "SW_039", FinalShowdown.Configure);
            register(FinalShowdown.Stage2DbfId, "SW_039t", FinalShowdown.Configure);
            register(FinalShowdown.Stage3DbfId, "SW_039t3", FinalShowdown.Configure);
            register(FinalShowdown.RewardEnchantDbfId, FinalShowdown.RewardEnchantId, FinalShowdown.ConfigureRewardEnchant);
            register(FinalShowdown.KurtrusDbfId, FinalShowdown.KurtrusId, FinalShowdown.ConfigureKurtrus);
            register(FinalShowdown.KurtrusEnchantDbfId, FinalShowdown.KurtrusEnchantId, FinalShowdown.ConfigureKurtrusEnchant);
            register(ArannaThrillSeeker.DbfId, "VAC_501", ArannaThrillSeeker.Configure);
            register(PatchesThePilot.DbfId, "VAC_933", PatchesThePilot.Configure);
            register(PatchesThePilot.ParachuteDbfId, PatchesThePilot.ParachuteId, PatchesThePilot.ConfigureParachute);
            register(SigilOfTime.DbfId, "YOG_401", SigilOfTime.Configure);
            register(Glide.DbfId, "SCH_356", Glide.Configure);
            register(IllidariStudiesLeague.DbfId, "YOP_001", IllidariStudiesLeague.Configure);
            register(SigilOfSilence.DbfId, "BAR_705", SigilOfSilence.Configure);
            register(SpiritOfTheTeam.DbfId, "TOY_028", SpiritOfTheTeam.Configure);
            register(DangerousCliffside.DbfId, "VAC_929", DangerousCliffside.Configure);
            register(GunslingerKurtrus.DbfId, "WW_401", GunslingerKurtrus.Configure);
            register(BartendOBot.DbfId, "WW_408", BartendOBot.Configure);
            register(Bibliomite.DbfId, "REV_511", Bibliomite.Configure);
            register(SigilOfAlacrity.DbfId, "SW_041", SigilOfAlacrity.Configure);
            register(SigilOfAlacrity.EnchantDbfId, SigilOfAlacrity.EnchantId, SigilOfAlacrity.ConfigureEnchant);
            register(HalveriaDarkraven.DbfId, "ETC_399", HalveriaDarkraven.Configure);
            register(HalveriaDarkraven.EnchantDbfId, HalveriaDarkraven.EnchantId, HalveriaDarkraven.ConfigureEnchant);
            register(WingsOfHate.DbfId, "ONY_016", WingsOfHate.Configure);
            register(127018, "CAP_105t", card => card.Implemented = true);   // 1/1 突袭海盗（顶替冲锋海盗代币），白板
            register(56592, "BT_922t", card => card.Implemented = true);     // 1/1 邪翼蝠，白板
            register(BallHog.DbfId, "TOY_642", BallHog.Configure);
            register(Tuskpiercer.DbfId, "BAR_330", Tuskpiercer.Configure);
            register(NeedForGreed.DbfId, "DED_506", NeedForGreed.Configure);
            register(FossilFanatic.DbfId, "TID_704", FossilFanatic.Configure);
            register(LesserOpalSpellstone.DbfId, "TOY_645", LesserOpalSpellstone.Configure);
            register(AbyssalDepths.DbfId, "TSC_608", AbyssalDepths.Configure);
            register(63407, "WC_701", Felrattler.Configure);           // 核心版同名卡（CORE_WC_701）的行为照搬

            // 猎人这一批（batch-19-hunter）。灵种的休眠走引擎现成的 DormantRules；ULD_156 不在这一批里：
            // 它的联赛行为另一路已经做了，不在这里重复登记。GDB_841 游侠斥候当时因缺「在你发现一张牌后」的
            // 完成事件被跳过；2026-12-13 起引擎有了通用的发现完成触发（Actions/DiscoverRules.AfterDiscover，
            // 发现完成处发事件），它在自己的文件 Sets/League/GDB_841.cs 里登记，TLC_483 的硬接也挪到了同一触发上。
            register(Birdwatching.DbfId, "VAC_408", Birdwatching.Configure);
            register(Birdwatching.EnchantDbfId, "VAC_408e", Birdwatching.ConfigureEnchant);
            register(ParrotSanctuary.DbfId, "VAC_409", ParrotSanctuary.Configure);
            register(ParrotSanctuary.EnchantDbfId, "VAC_409e", ParrotSanctuary.ConfigureEnchant);
            register(Serpentbloom.DbfId, "WC_007", Serpentbloom.Configure);
            register(Serpentbloom.EnchantDbfId, "WC_007e", Serpentbloom.ConfigureEnchant);
            register(WoundPrey.DbfId, "BAR_801", WoundPrey.Configure);   // 土狼 BAR_035t 引擎自带，不重复登记
            register(HopeOfQuelThalas.DbfId, "RLK_828", HopeOfQuelThalas.Configure);
            register(HopeOfQuelThalas.EnchantDbfId, "RLK_828e", HopeOfQuelThalas.ConfigureEnchant);
            register(DevouringSwarm.DbfId, "SW_460", DevouringSwarm.Configure);
            register(ObserverOfMyths.DbfId, "TTN_078", ObserverOfMyths.Configure);
            register(ObserverOfMyths.EnchantDbfId, "TTN_078e", ObserverOfMyths.ConfigureEnchant);
            register(AwakeningTremors.DbfId, "TTN_081", AwakeningTremors.Configure);
            register(AwakeningTremors.TokenDbfId, "TTN_081t", AwakeningTremors.ConfigureToken);   // 4/1 冰虫，白板
            register(SneakySnakes.DbfId, "WW_806", SneakySnakes.Configure);
            register(SneakySnakes.TokenDbfId, "WW_806t", SneakySnakes.ConfigureToken);   // 潜行的蛇，白板
            register(TheldurinTheLost.DbfId, "WW_815", TheldurinTheLost.Configure);
            register(TheldurinTheLost.EnchantDbfId, "WW_815e", TheldurinTheLost.ConfigureEnchant);
            register(SelectiveBreeder.DbfId, "CS3_015", SelectiveBreeder.Configure);
            register(SelectiveBreeder.LegDbfId, "LEG_CS3_015", SelectiveBreeder.Configure);
            register(SpiritPoacher.DbfId, "REV_360", SpiritPoacher.Configure);
            register(SpiritPoacher.CoreDbfId, "CORE_REV_360", SpiritPoacher.Configure);
            register(SpiritPoacher.FoxDbfId, "REV_360t", SpiritPoacher.ConfigureFox);
            register(SpiritPoacher.BearDbfId, "REV_360t1", SpiritPoacher.ConfigureBear);
            register(SpiritPoacher.StagDbfId, "REV_360t2", SpiritPoacher.ConfigureStag);
            register(SpiritPoacher.WildbowDbfId, "REV_360t4", SpiritPoacher.ConfigureWildbow);   // 4/2 巨弓，白板
            register(WildSpirits.DbfId, "REV_361", WildSpirits.Configure);
            register(WildSpirits.CoreDbfId, "CORE_REV_361", WildSpirits.Configure);
            register(BargainBin.DbfId, "MIS_105", BargainBin.Configure);
            register(PatchworkPals.DbfId, "TOY_353", PatchworkPals.Configure);
            register(PatchworkPals.EnchantDbfId, "TOY_353e", PatchworkPals.ConfigureEnchant);
            register(Zombeees.DbfId, "NX2_013", Zombeees.Configure);
            register(Zombeees.ImprovedDbfId, "NX2_013t2", Zombeees.ConfigureImproved);
            register(Zombeees.BeeDbfId, "NX2_013t", Zombeees.ConfigureBee);   // 1/1 尸蜂，白板
            register(Zombeees.BigBeeDbfId, "NX2_013t3", Zombeees.ConfigureBee);   // 2/2 尸蜂，白板
            register(BeastmasterLeoroxx.DbfId, "BT_214", BeastmasterLeoroxx.Configure);
            register(DoggieBiscuit.DbfId, "CORE_DED_009", DoggieBiscuit.Configure);
            register(Aralon.DbfId, "CORE_REV_363", Aralon.Configure);
            register(StranglethornHeart.DbfId, "ETC_208", StranglethornHeart.Configure);
            register(TrinketTracker.DbfId, "NX2_014", TrinketTracker.Configure);

            // —— 06 中立（第 3 批）：20 张卡和它们的衍生牌。清单里的 DRG_082 黏指狗头人不在这一批：
            // 它的联赛行为另一路已经做了（M3 第一批的 Sets/DRG/DragonsCards.cs 里有一份登记），
            // 同一个 dbfId 只能登记一次，这里再登记会在合并后把整张卡表炸掉（见 docs/PITFALLS.md）。
            // MAW_032 无语的证人（「奥秘不会被揭示」）没有登记：需要引擎在秘密触发验证里加一道全局
            // 闸门，属于引擎级机制，这一轮不做（见 LeagueNeutral3Proof 的说明）。
            // CORE_FP1_030 洛欧塞布和 CORE_LOE_011 雷诺·杰克逊也没有登记：它们是 FP1_030/LOE_011 的
            // 2026 核心版印刷，老印刷在自带卡表里已有行为且不在冻结清单里（已在补进池的名单里），
            // 再实现一份会让补进池的名单里出现同一张卡的两个印刷，league-pool 的去重检查过不去；
            // 「补进池时同身份只取一张」的去重要改 LeaguePools.Extras（引擎），这一轮不做。
            register(RustrotViper.DbfId, "SW_072", RustrotViper.Configure);
            register(DrinkServer.DbfId, "VAC_461", DrinkServer.Configure);
            register(Griftah.DbfId, "VAC_959", Griftah.Configure);
            // 护符一对两号：真品是 t 后缀（牌面无机关），伪劣版是去掉 t 的那号（斜体机关在它身上）。
            register(108978, "VAC_959t01t", Griftah.ConfigureMindControl);
            register(108974, "VAC_959t01", Griftah.ConfigureMindControlPhony);
            register(108977, "VAC_959t01e", Griftah.ConfigureControlRevert);
            register(108979, "VAC_959t01e2", Griftah.ConfigureHumility);
            register(109035, "VAC_959t05t", Griftah.ConfigureLegendaries);
            register(109034, "VAC_959t05", Griftah.ConfigureLegendariesPhony);
            register(109037, "VAC_959t06t", Griftah.ConfigureSummons);
            register(109036, "VAC_959t06", Griftah.ConfigureSummonsPhony);
            register(115992, "VAC_959t06e", Griftah.ConfigureForgery);
            register(109039, "VAC_959t07t", Griftah.ConfigureDamage);
            register(109038, "VAC_959t07", Griftah.ConfigureDamagePhony);
            register(109041, "VAC_959t08t", Griftah.ConfigureHeal);
            register(109040, "VAC_959t08", Griftah.ConfigureHealPhony);
            register(109043, "VAC_959t09t", Griftah.ConfigureDraw);
            register(109042, "VAC_959t09", Griftah.ConfigureDrawPhony);
            register(109045, "VAC_959t10t", Griftah.ConfigureDiscount);
            register(109044, "VAC_959t10", Griftah.ConfigureDiscountPhony);
            register(GreedyPartner.DbfId, "WW_901", GreedyPartner.Configure);
            register(Deathwarden.DbfId, "YOP_012", Deathwarden.Configure);
            register(Deathwarden.MuteDbfId, Deathwarden.MuteId, Deathwarden.ConfigureMute);
            register(FelfireDeadeye.DbfId, "YOP_030", FelfireDeadeye.Configure);
            register(Kiljaeden.DbfId, "GDB_145", Kiljaeden.Configure);
            register(Kiljaeden.GrowthEnchantDbfId, Kiljaeden.GrowthEnchantId, Kiljaeden.ConfigureGrowthEnchant);
            register(AlexstraszaLifeBinder.DbfId, "LEG_CS3_031", AlexstraszaLifeBinder.Configure);
            register(ThaddiusMonstrosity.DbfId, "NX2_033", ThaddiusMonstrosity.Configure);
            register(Thunderbringer.DbfId, "WW_440", Thunderbringer.Configure);
            register(IrondeepTrogg.DbfId, "AV_137", IrondeepTrogg.Configure);
            register(ScrapyardColossus.DbfId, "BT_155", ScrapyardColossus.Configure);
            register(ScrapyardColossus.FelcrackedDbfId, "BT_155t", ScrapyardColossus.ConfigureFelcracked);
            register(SplittingSpacerock.DbfId, "GDB_331", SplittingSpacerock.Configure);
            register(SplittingSpacerock.BoulderDbfId, "GDB_331t1", SplittingSpacerock.ConfigureBoulder);
            register(SplittingSpacerock.FlystoneDbfId, "GDB_331t2", SplittingSpacerock.ConfigureFlystone);
            register(SplittingSpacerock.GravelDbfId, "GDB_331t3", SplittingSpacerock.ConfigureGravel);
            register(Peasant.DbfId, "SW_319", Peasant.Configure);
            register(GoldPanner.DbfId, "WW_391", GoldPanner.Configure);
            register(Rally.DbfId, "YOP_009", Rally.Configure);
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
