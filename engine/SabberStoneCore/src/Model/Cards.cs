#region copyright
// SabberStone, Hearthstone Simulator in C# .NET Core
// Copyright (C) 2017-2019 SabberStone Team, darkfriend77 & rnilva
//
// SabberStone is free software: you can redistribute it and/or modify
// it under the terms of the GNU Affero General Public License as
// published by the Free Software Foundation, either version 3 of the
// License.
// SabberStone is distributed in the hope that it will be useful,
// but WITHOUT ANY WARRANTY; without even the implied warranty of
// MERCHANTABILITY or FITNESS FOR A PARTICULAR PURPOSE.  See the
// GNU Affero General Public License for more details.
#endregion
using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Linq;
using System.Text;
using SabberStoneCore.Enums;
using SabberStoneCore.Loader;
using static SabberStoneCore.Model.Cards;

namespace SabberStoneCore.Model
{
	/// <summary>
	/// Provides helper methods for filtering the entire card set.
	/// </summary>
	public static class Cards
	{
		/// <summary>
		/// Object holding the information of all known cards.
		/// </summary>
		private static readonly CardContainer Data;

		/// <summary>
		/// Specifies which card sets combine into the STANDARD set.
		/// </summary>
		public static CardSet[] StandardSets { get; } = {
			CardSet.CORE_MODERN,

			CardSet.CORE,
			CardSet.EXPERT1,

			CardSet.GILNEAS, // 2018 The Witchwood
			CardSet.BOOMSDAY, // 2018 The Boomsday Project
			CardSet.TROLL, // 2018 Rastakhan’s Rumble

			CardSet.DALARAN, // 2019 Rise of Shadows
			CardSet.ULDUM, // 2019 Saviors of Uldum
			CardSet.DRAGONS // 2019 Descent of Dragons
		};

		/// <summary>
		/// Specifies which card sets combine into the WILD set.
		/// </summary>
		public static CardSet[] WildSets { get; } = {
			CardSet.CORE_MODERN,

			// standard
			CardSet.CORE,
			CardSet.EXPERT1,

			CardSet.GILNEAS,
			CardSet.BOOMSDAY,
			CardSet.TROLL,
			CardSet.DALARAN,
			CardSet.ULDUM,
			CardSet.DRAGONS,

			// wild
			CardSet.BRM,
			CardSet.GVG,
			CardSet.NAXX,
			CardSet.LOE,
			CardSet.TGT,
			CardSet.OG,
			CardSet.KARA,
			CardSet.GANGS,
			CardSet.UNGORO,
			CardSet.ICECROWN,
			CardSet.LOOTAPALOOZA,

			// hall of fame
			CardSet.HOF
		};

		/// <summary>
		/// Defines all card classes that can be used for deck creation.
		/// </summary>
		// Preserve LegacyV1 random class pools; new heroes are explicitly selectable.
		public static CardClass[] HeroClasses => new[]
		{
			CardClass.DRUID,
			CardClass.HUNTER,
			CardClass.PALADIN,
			CardClass.ROGUE,
			CardClass.SHAMAN,
			CardClass.WARLOCK,
			CardClass.MAGE,
			CardClass.PRIEST,
			CardClass.WARRIOR
		};

		#region CARD_SETUP

		static Cards()
		{
			// Fetch all cards.
			var cardLoader = new CardLoader();
			Card[] cards = cardLoader.Load();

			//string json = File.ReadAllText(CardLoader.Path + @"SabberStone\HSProtoSim\Loader\Data\cardData.json");
			//string json = File.ReadAllText(Environment.CurrentDirectory + @"\cardData.json");
			//var cards = JsonConvert.DeserializeObject<IEnumerable<Card>>(Resources.cardDataJson);
			//File.WriteAllText(CardLoader.Path + @"SabberStone\HSProtoSim\Loader\Data\cardDataJson.txt", JsonConvert.SerializeObject(cards, Formatting.Indented));
			// Set as card definitions

			Data = new CardContainer();
			Data.Load(cards);
            foreach (var card in cards)
            {
                card.Shatter?.Validate();
                if (card.HandProgress != null && (Cards.FromId(card.HandProgress.TargetId) == null ||
                    card[GameTag.TAG_SCRIPT_DATA_NUM_1] != card.HandProgress.Initial))
                    throw new InvalidOperationException("Invalid exported hand progress declaration.");
            }
            // 注能、腐化的快速开关按卡定义算一次，不再由 HandProgressDefinition 构造函数改写静态状态。
            Actions.HandProgressRules.UseDeclarations(cards);

            // Frozen compatibility inputs retain definition order and historical class-pool quirks.
            AllStandard = LegacyGenerationV1.Get("AllStandard");
            AllWild = LegacyGenerationV1.Get("AllWild");
            foreach (string name in LegacyGenerationV1.Names.Where(n => n.StartsWith("Standard/Class/", StringComparison.Ordinal)))
                Standard.Add((CardClass)Enum.Parse(typeof(CardClass), name.Substring("Standard/Class/".Length)), LegacyGenerationV1.Get(name));
            foreach (string name in LegacyGenerationV1.Names.Where(n => n.StartsWith("Wild/Class/", StringComparison.Ordinal)))
                Wild.Add((CardClass)Enum.Parse(typeof(CardClass), name.Substring("Wild/Class/".Length)), LegacyGenerationV1.Get(name));
            StandardCostMinionCards = LegacyGenerationV1.Names.Where(n => n.StartsWith("Standard/Cost/", StringComparison.Ordinal))
                .ToDictionary(n => int.Parse(n.Substring("Standard/Cost/".Length), System.Globalization.CultureInfo.InvariantCulture), n => LegacyGenerationV1.Get(n).ToList());
            WildCostMinionCards = LegacyGenerationV1.Names.Where(n => n.StartsWith("Wild/Cost/", StringComparison.Ordinal))
                .ToDictionary(n => int.Parse(n.Substring("Wild/Cost/".Length), System.Globalization.CultureInfo.InvariantCulture), n => LegacyGenerationV1.Get(n).ToList());

			// DH has no V1 frozen entry; its live pools must not expand any legacy nine-class input.
			// 老式池的口径见 InLegacyRandomPools：上游数据自带的排除照旧，联赛后补的卡留在联赛；
			// 标准窗口里的新版卡（BE 等）按版本派生进池——和下面死骑分支的 projectStandard 同一立场。
			var demonHunterCards = All.Where(c => c.Collectible && c.Implemented && c.Type != CardType.HERO &&
				InLegacyRandomPools(c) &&
				(c.Class == CardClass.DEMONHUNTER ||
				 c.Class == CardClass.NEUTRAL && c.MultiClassGroup == 0)).ToArray();
			Standard[CardClass.DEMONHUNTER] = demonHunterCards.Where(c => StandardSets.Contains(c.Set)).ToList().AsReadOnly();
			Wild[CardClass.DEMONHUNTER] = demonHunterCards.ToList().AsReadOnly();

            // Project Standard registry is normalized to CORE and the six modern sets, including BE.
            // Explicit DK class cards bypass legacy exclusions; neutral candidates keep frozen compatibility.
            // Retail 26.0.4 (as offline_pools.py): cards costing three runes of any mix are never generated.
            var projectStandard = new HashSet<string>(CardSets.Client.StandardSets.CollectibleIds);
            var deathKnightCards = All.Where(c => c.Collectible && c.Implemented && c.Type != CardType.HERO &&
                Actions.CardClassRules.IsAllowedInDeck(c, CardClass.DEATHKNIGHT) &&
                c[GameTag.COST_BLOOD] + c[GameTag.COST_FROST] + c[GameTag.COST_UNHOLY] < 3 &&
                (c.Class != CardClass.NEUTRAL || c[GameTag.MULTIPLE_CLASSES] != 0 ||
                 InLegacyRandomPools(c) && c.MultiClassGroup == 0)).ToArray();
            Standard[CardClass.DEATHKNIGHT] = deathKnightCards.Where(c =>
                c.Class == CardClass.NEUTRAL && c[GameTag.MULTIPLE_CLASSES] == 0
                    ? StandardSets.Contains(c.Set) : projectStandard.Contains(c.Id)).ToList().AsReadOnly();
            Wild[CardClass.DEATHKNIGHT] = deathKnightCards.ToList().AsReadOnly();

			// Basic Totems
            BasicTotems = LegacyGenerationV1.Get("BasicTotems");

			// 纯摆设卡不进卡表（HERO Deathwing）：剔除清单在 card-table-removals 目录。
			foreach (string removedId in LoadCardTableRemovals())
				Data.Cards.Remove(removedId);
		}

		#endregion

		// 常备策划数据迁 facts/league/catalogs/：默认英雄表、
		// 客户端 asset id 映射表、卡表剔除清单。装载照 FabledRules.LoadBundles 模式——目录缺失或
		// 键不合法直接抛错；行序无关（都是按键查表）。
		private static readonly IReadOnlyDictionary<CardClass, string> DefaultHeroes = LoadDefaultHeroes();
		private static readonly IReadOnlyDictionary<int, string> HeroPowerAssets = LoadHeroPowerAssets();
		private static readonly IReadOnlyDictionary<int, string> AssetIdOverrides = LoadAssetIdOverrides();

		private static IReadOnlyDictionary<CardClass, string> LoadDefaultHeroes()
		{
			var heroes = new Dictionary<CardClass, string>();
			foreach (var row in Loader.Catalogs.Require("default-heroes").EnumerateObject())
			{
				if (!Enum.TryParse(row.Name, out CardClass cardClass))
					throw new InvalidOperationException("catalogs: default-heroes holds unknown card class " + row.Name + ".");
				heroes.Add(cardClass, row.Value.GetString());
			}
			return heroes;
		}

		private static IReadOnlyDictionary<int, string> LoadHeroPowerAssets()
		{
			var powers = new Dictionary<int, string>();
			foreach (var row in Loader.Catalogs.Require("hero-power-assets").EnumerateObject())
				powers.Add(int.Parse(row.Name, System.Globalization.CultureInfo.InvariantCulture), row.Value.GetString());
			return powers;
		}

		private static IReadOnlyDictionary<int, string> LoadAssetIdOverrides()
		{
			var overrides = new Dictionary<int, string>();
			foreach (var row in Loader.Catalogs.Require("asset-id-overrides").EnumerateObject())
				overrides.Add(int.Parse(row.Name, System.Globalization.CultureInfo.InvariantCulture), row.Value.GetString());
			return overrides;
		}

		private static IReadOnlyList<string> LoadCardTableRemovals() =>
			Loader.Catalogs.IdArray("card-table-removals");

		#region FILTERS

		/// <summary>
		/// Returns all known cards.
		/// </summary>
		public static IEnumerable<Card> All => Data.Cards.Values;

		/// <summary>
		/// Returns the count of all known cards.
		/// </summary>
		public static int Count => Data.Cards.Count;

		/// <summary>
		/// Retrieves all wild cards ordered by card class.
		/// </summary>
		public static Dictionary<CardClass, IReadOnlyList<Card>> Wild { get; } = new Dictionary<CardClass, IReadOnlyList<Card>>();

		/// <summary>
		/// Retrieves all standard cards ordered by card class.
		/// </summary>
		public static Dictionary<CardClass, IReadOnlyList<Card>> Standard { get; } = new Dictionary<CardClass, IReadOnlyList<Card>>();

		/// <summary>
		/// All cards belonging to the Standard set.
		/// </summary>
		public static ReadOnlyCollection<Card> AllStandard { get; }

		/// <summary>
		/// All cards belonging to the Wild set.
		/// </summary>
		public static ReadOnlyCollection<Card> AllWild { get; }

		/// <summary>
		/// A list of the four basic totems.
		/// [0]: Healing
		/// [1]: Searing
		/// [2]: Stoneclaw
		/// [3]: Wraith of Air
		/// </summary>
		public static IReadOnlyList<Card> BasicTotems { get; private set; }

		/// <summary>
		/// Retrieves the specified set of cards, sorted by <see cref="CardClass"/>.
		/// </summary>
		/// <param name="formatType"></param>
		/// <returns></returns>
		public static Dictionary<CardClass, IReadOnlyList<Card>> FormatTypeClassCards(FormatType formatType) => formatType == FormatType.FT_STANDARD ? Standard : Wild;

		/// <summary>
		/// Retrieves the specifified set of cards.
		/// </summary>
		/// <param name="formatType"></param>
		/// <returns></returns>
		public static IEnumerable<Card> FormatTypeCards(FormatType formatType) => formatType == FormatType.FT_STANDARD ? AllStandard : AllWild;

		/// <summary>The match's random-effect pool (policy: GameConfig.PoolFormat). See RandomPools.MatchRandomPool.</summary>
		public static RandomPools.MatchRandomPool RandomPool(Game game, PoolDestination destination = PoolDestination.Other, Model.Entities.IEntity source = null) => RandomPools.MatchRandomPool.For(game, destination, source);

		/// <summary>
		/// Checks implemented deck-card legality against the configured format sets, independently of random-generation pools.
		/// Includes collectible Hero cards; this is not a complete deck validator or a current rotation policy.
		/// </summary>
		public static bool IsFormatLegal(Card card, FormatType formatType) =>
			card != null && card.Collectible && card.Implemented && !card.Id.StartsWith("HERO", StringComparison.Ordinal) &&
			(ClassicMatchCatalog.Contains(card.Id)
				? formatType == FormatType.FT_CLASSIC && card.Set == CardSet.VANILLA
				: formatType == FormatType.FT_WILD || formatType == FormatType.FT_STANDARD && StandardSets.Contains(card.Set));

		/// <summary>
		/// Returns the default hero class card.
		/// ex; Returns Grommash for the WARRIOR class.
		/// </summary>
		/// <param name="cardClass"></param>
		/// <returns></returns>
		public static Card HeroCard(CardClass cardClass)
		{
			//return All.FirstOrDefault(c => c.Type == CardType.HERO && c.Id.StartsWith("HERO") && c.Class == cardClass);
			// 职业 → 默认英雄卡：查 default-heroes 目录；未列职业照旧抛错。
			if (DefaultHeroes.TryGetValue(cardClass, out string heroId))
				return FromId(heroId);
			throw new NotImplementedException();
		}

		/// <summary>
		/// Returns a sequence of all known hero cards.
		/// </summary>
		/// <returns></returns>
		public static IEnumerable<Card> HeroCards()
		{
			return All.Where(c => c.Type == CardType.HERO && c.Id.StartsWith("HERO"));
		}

		/// <summary>
		/// 老式随机池（冻结快照时代）收不收这张卡：上游数据自带的排除（tag 2936/4445，只读）之外，
		/// 联赛后补的卡一律留在联赛（SabberStoneCore.Loader.LeagueFacts.IsLeagueAdded）。归属的版本口径
		/// 在 SabberStoneCore.Loader.StandardSets（Card.PoolMode）；卡文件不手写归属标志。
		/// </summary>
		// 引擎侧登记「不进老式随机池」的特殊卡（机制衍生物、VAN_ 重印、活动卡的 Configure）：归属标志退役后，
		// 这类机械卡的排除按类别在 Configure 里声明（普通收集卡的归属按版本派生，卡文件不许再手写标志）。
		private static readonly HashSet<string> LegacyExcludedIds = new HashSet<string>(StringComparer.Ordinal);

		/// <summary>引擎的 Configure 给特殊卡声明老式池排除；与 LeagueAddedIds 同一时序（Configure 先于池构建）。</summary>
		internal static void DeclareLegacyPoolExclusion(Card card) => LegacyExcludedIds.Add(card.Id);

		/// <summary>DeclareRuntimeDefinition 登进表的 id（facts 无行的运行时构造定义）——注册表来源审计用。</summary>
		private static readonly HashSet<string> RuntimeDeclaredIds = new HashSet<string>(StringComparer.Ordinal);

		/// <summary>
		/// facts 无行的运行时构造卡（联赛 token/附魔）登记进卡表：快照序列化按 FromId 短路成 CardDefinition，
		/// ContinuationRegistry 构造遍历才能键其 Power 图里的委托（只认 Power 图里登记过的委托）。
		/// 须在任何对局开始前（Configure 期）调用；重复登记幂等。
		/// </summary>
		internal static void DeclareRuntimeDefinition(Card card)
		{
			if (card == null) throw new ArgumentNullException(nameof(card));
			Data.Cards[card.Id] = card;
			card.IsRuntimeDefined = true;
			RuntimeDeclaredIds.Add(card.Id);
		}

		/// <summary>facts 无行、由卡文件运行时构造登记的定义 id 集合（只读）——封闭性审计的第三类来源。</summary>
		internal static IReadOnlyCollection<string> RuntimeDefinedIds => RuntimeDeclaredIds;

		internal static bool InLegacyRandomPools(Card card) =>
			!card.ExcludeFromLegacyRandomPools && !LeagueFacts.IsLeagueAdded(card.Id) && !LegacyExcludedIds.Contains(card.Id);

		/// <summary>
		/// Returns matching DK HeroPower Card of given Asset Id using direct mapping.
		/// </summary>
		public static Card GetHeroPower(int assetId)
		{
			// 客户端 asset id → 英雄技能卡：映射在 hero-power-assets 目录，先查目录，未命中走 FromAssetId 兜底。
			if (HeroPowerAssets.TryGetValue(assetId, out string powerId))
				return FromId(powerId);
				// New client Hero cards carry a real dbfId rather than a hardcoded DK mapping.
                    Card power = FromAssetId(assetId);
                    if (power != null && power.Type == CardType.HERO_POWER) return power;
                    throw new NotImplementedException("Unknown Hero Power dbfId: " + assetId);
		}

		/// <summary>
		/// Retrieves the specified set of cards, sorted by <see cref="GameTag.COST"/>.
		/// </summary>
		/// <param name="formatType"></param>
		/// <returns></returns>
		public static Dictionary<int, List<Card>> CostMinionCards(FormatType formatType) => formatType == FormatType.FT_STANDARD ? StandardCostMinionCards : WildCostMinionCards;

		private static readonly Dictionary<int, List<Card>> StandardCostMinionCards;
		private static readonly Dictionary<int, List<Card>> WildCostMinionCards;


		/// <summary>
		/// Return a specific card from the given ID.
		/// </summary>
		/// <param name="cardId"></param>
		/// <returns></returns>
		public static Card FromId(string cardId)
		{
			// 别名的键被 Bind 从注册表删掉了(Load/CardAliases.cs), 所以查不到时按别名表解析;
			// 对真没有的 ID 这里返回 null, 不再让 Dictionary 索引器抛 KeyNotFoundException。
			return Data.Cards.TryGetValue(cardId, out var card) ? card : Loader.CardAliases.FromId(cardId);
		}

		/// <summary>
		/// Returns the first collectible card that matches the provided name.
		/// 
		/// This string MUST be localized into the loaded language!
		/// </summary>
		/// <param name="cardName"></param>
		/// <returns></returns>
		public static Card FromName(string cardName)
		{
			return Data.Cards.FirstOrDefault(x => x.Value.Name == cardName && x.Value.Collectible).Value;
		}

		/// <summary>
		/// Returns the first card that matches the provided asset id.
		/// </summary>
		/// <param name="assetId"></param>
		/// <returns></returns>
		public static Card FromAssetId(int assetId)
		{
			// asset id 冲突时点名具体卡（多卡共用一个 asset id，索引先到先得）：迁 asset-id-overrides 目录
			// 命中目录直接返回，未命中走索引——与原有特判顺序一致。
			if (AssetIdOverrides.TryGetValue(assetId, out string overriddenId))
				return FromId(overriddenId);
			var index = _assetIndex;
			if (index == null || _assetIndexCount != Data.Cards.Count)
			{
				// First card per asset id, as the linear scan this replaces returned.
				index = new Dictionary<int, Card>();
				foreach (var card in Data.Cards.Values) if (!index.ContainsKey(card.AssetId)) index.Add(card.AssetId, card);
				_assetIndexCount = Data.Cards.Count; _assetIndex = index;
			}
			return index.TryGetValue(assetId, out var found) ? found : Loader.CardAliases.FromDbf(assetId);
		}
		private static volatile Dictionary<int, Card> _assetIndex;
		private static int _assetIndexCount;

		#endregion

		/// <summary>
		/// Returns a string representation of the provided card set.
		/// </summary>
		/// <param name="cardSet"></param>
		/// <returns></returns>
		public static string CardSetToName(CardSet cardSet)
		{
			switch (cardSet)
			{
				case CardSet.CORE_MODERN:
					return "Core";
				case CardSet.CORE:
					return "Basic";
				case CardSet.EXPERT1:
					return "Classic";
				case CardSet.HOF:
					return "Hall of Fame";
				case CardSet.NAXX:
					return "Curse of Naxxramas";
				case CardSet.GVG:
					return "Goblins vs Gnomes";
				case CardSet.BRM:
					return "Blackrock Mountain";
				case CardSet.TGT:
					return "The Grand Tournament";
				case CardSet.LOE:
					return "The League of Explorers";
				case CardSet.OG:
					return "Whispers of the Old Gods";
				case CardSet.KARA:
					return "One Night in Karazhan";
				case CardSet.GANGS:
					return "Mean Streets of Gadgetzan";
				case CardSet.UNGORO:
					return "Journey to Un\'Goro";
				case CardSet.ICECROWN:
					return "Knights of the Frozen Throne";
				case CardSet.LOOTAPALOOZA:
					return "Kobolds and Catacombs";
				case CardSet.GILNEAS:
					return "The Witchwood";
				case CardSet.BOOMSDAY:
					return "The Boomsday Project";
				case CardSet.TROLL:
					return "Rastakhan\'s Rumble";
				case CardSet.DALARAN:
					return "Rise of Shadows";
				case CardSet.ULDUM:
					return "Saviors of Uldum";
				case CardSet.DRAGONS:
					return "Descent of Dragons";
				default:
					throw new ArgumentOutOfRangeException(nameof(cardSet), cardSet, null);
			}
		}

		/// <summary>
		/// Returns a string with the card implementation statistics.
		/// </summary>
		/// <returns></returns>
		public static string Statistics()
		{
			IEnumerable<Card> standard = All.Where(c => c.Collectible && StandardSets.Contains(c.Set));
			IEnumerable<Card> wild = All.Where(c => c.Collectible);
			var implemented = standard.Where(p => p.Implemented)
				.GroupBy(p => p.Set)
				.Select(t => new { Key = t.Key, Count = t.Count() });
			var implementedWild = wild.Where(p => p.Implemented)
				.GroupBy(p => p.Set)
				.Select(t => new { Key = t.Key, Count = t.Count() });
			var all = standard
				.GroupBy(p => p.Set)
				.Select(t => new { Key = t.Key, Count = t.Count() });
			var allWild = wild
				.GroupBy(p => p.Set)
				.Select(t => new { Key = t.Key, Count = t.Count() });

			var str = new StringBuilder();

			int totImpl = 0;
			int totCards = 0;
			foreach (CardSet set in StandardSets)
			{
				int impl = implemented.FirstOrDefault(p => p.Key == set)?.Count ?? 0;
				totImpl += impl;
				int tot = all.FirstOrDefault(p => p.Key == set).Count;
				str.AppendLine($"{CardSetToName(set)} => {impl * 100 / tot}% from {tot} Cards");
				totCards += tot;
			}

			str.AppendLine($"Total Standard => {totImpl * 100 / totCards}% from {totCards} Cards");
			str.AppendLine();

			totImpl = 0;
			totCards = 0;
			foreach (CardSet set in WildSets)
			{
				int impl = implementedWild.FirstOrDefault(p => p.Key == set)?.Count ?? 0;
				totImpl += impl;
				int tot = allWild.FirstOrDefault(p => p.Key == set).Count;
				str.AppendLine($"{CardSetToName(set)} => {impl * 100 / tot}% from {tot} Cards");
				totCards += tot;
			}

			str.AppendLine($"Total Wild => {totImpl * 100 / totCards}% from {totCards} Cards");

			IEnumerable<IGrouping<CardSet, Card>> notImplementedStandard = standard
				.Where(c => !c.Implemented)
				.GroupBy(c => c.Set);

			str.AppendLine("### Not yet implemented standard cards");
			foreach (IGrouping<CardSet, Card> group in notImplementedStandard)
			{
				str.AppendLine($"#### {CardSetToName(group.Key)}");
				foreach (Card c in group)
				{
					str.AppendLine($"- [{c.Id}] {c.Name}");
				}
			}

			str.AppendLine();

			IEnumerable<IGrouping<CardSet, Card>> notImplementedWild = wild
				.Where(c => !c.Implemented)
				.GroupBy(c => c.Set)
				.Where(c => WildSets.Contains(c.Key) && !StandardSets.Contains(c.Key));

			str.AppendLine("### Not yet implemented wild cards");
			foreach (IGrouping<CardSet, Card> group in notImplementedWild)
			{
				str.AppendLine($"#### {CardSetToName(group.Key)}");
				foreach (Card c in group)
				{
					str.AppendLine($"- [{c.Id}] {c.Name}");
				}
			}

			return str.ToString();
		}
	}
}
