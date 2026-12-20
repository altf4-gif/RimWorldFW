# Factions of Ideologies — дизайн-документ

**Игра:** RimWorld 1.6.4871
**DLC:** Royalty, Ideology, Biotech, Anomaly, Odyssey
**Принцип:** только ванильное оружие и одежда (Core + официальные DLC). Никаких кастомных ThingDef'ов под снаряжение — только `FactionDef`, `PawnKindDef`, `IdeoPresetDef` и XML-патчи тегов.

**Структура проекта:** каждая фракция — **отдельный мод**. Плюс один общий мод-фреймворк `0_Core` — матрица отношений, общие утилиты и C#.

---

## 1. Сводная таблица

| # | Фракция | defName | Тех | Идеология (мемы) | Цвет |
|---|---------|---------|-----|------------------|------|
| 1 | Союз Трудовых Республик | `Faction_STR` — определение фракции коммунистов | Industrial | Collectivist + Loyalist | красный |
| 2 | Вольные Коммуны | `Faction_FreeCommunes` — определение фракции анархистов | Industrial | Individualist + Raider | чёрный |
| 3 | Консорциум | `Faction_Consortium` — определение фракции монополистов | Spacer | Individualist + HighLife + Transhumanist | золотой |
| 4 | Северная Директория | `Faction_NorthernDirectorate` — определение фракции России | Industrial | Supremacist + Loyalist | стальной синий |
| 5 | Выжженные Штаты | `Faction_BurnedStates` — определение постъядерных США | Neolithic–Industrial | Individualist + Loyalist | выцветший синий |
| 6 | Мандат Алгоритма | `Faction_DigitalMandate` — определение ИИ-Китая | Spacer | Transhumanist + Collectivist | бирюзовый |
| 7 | Халифат Песков | `Faction_SandsCaliphate` — определение исламской теократии | Medieval–Industrial | Islamic origin + Proselytizer + Loyalist | зелёный/песочный |
| 8 | Форум | `Faction_EconomicForum` — определение Европейского форума | Spacer | Supremacist + Loyalist + Transhumanist | синий ЕС |
| 9 | Проект Венера | `Faction_VenusProject` — определение утопии Фреско | Spacer/Ultra | Transhumanist + NaturePrimacy + Proselytizer | белый/бирюзовый |
| 10 | Железный Порядок (фашисты) | `Faction_IronOrder` — определение фашистов | Industrial | Supremacist + Raider + Loyalist | чёрно-серый |
| 11 | Подгорный Народ (кроты) | `Faction_MolePeople` — определение пещерного народа | Neolithic–Industrial | Tunneler + Loyalist | каменно-коричневый |
| 12 | Небесный Народ | `Faction_Skyfolk` — определение жителей летающих островов | Spacer | Shipborn + Loyalist | небесно-голубой |
| 13 | Община (евреи) | `Faction_JewishCommunity` — определение еврейской общины | Industrial | AM_Structure_Jewish + Loyalist | сине-белый |
| 14 | Атомный Череп | `Faction_AtomSkull` — определение культа конца света | Industrial–Spacer | Inhuman + Raider + Ritualist | костяной/чёрный |
| 15 | Патрикратия | `Faction_Patricracy` — определение поселения клонов | Industrial–Spacer | Supremacist + Loyalist + Transhumanist | бледно-серый |
| 16 | Картель | `Faction_Cartel` — определение картеля | Industrial | HighLife + Raider + Individualist | зелёно-жёлтый |
| 17 | Ледниглы | `Faction_IceNeedles` — определение полярной фракции | Industrial | Loyalist + Individualist | ледяной бело-голубой |
| 18 | Кенозисы | `Faction_Kenoses` — определение фракции «кенозисов» (kenoses — мн. ч. от kenosis) | Industrial–Spacer | Collectivist + Supremacist + Proselytizer | индиго/фиолетовый |

---

## 2. Технические принципы (как это делается)

### 2.1. Снаряжение

Снаряжение пешки задаётся в `PawnKindDef` — определении типа пешки:

```xml
<PawnKindDef ParentName="FactionBasePawn">
  <defName>STR_Rifleman</defName>              <!-- уникальное имя этого типа пешки -->
  <label>rifleman</label>                      <!-- подпись в игре -->
  <combatPower>70</combatPower>                <!-- боевая сила для баланса рейдов -->

  <!-- ТОЧНАЯ одежда: гарантированно эти вещи -->
  <apparelRequired>                            <!-- обязательная одежда -->
    <li>Apparel_CollarShirt</li>               <!-- рубашка на пуговицах -->
    <li>Apparel_Pants</li>                     <!-- штаны -->
    <li>Apparel_FlakVest</li>                  <!-- бронежилет -->
    <li>Apparel_SimpleHelmet</li>              <!-- простой шлем -->
  </apparelRequired>

  <!-- Оружие: по ванильным тегам -->
  <weaponTags>                                 <!-- теги оружия -->
    <li>AssaultRifle</li>                      <!-- штурмовые винтовки -->
  </weaponTags>
  <weaponMoney>800~1200</weaponMoney>          <!-- бюджет на оружие -->
  <apparelColor>(0.55, 0.10, 0.10)</apparelColor> <!-- цвет одежды (тёмно-красный) -->
</PawnKindDef>
```

- `apparelRequired` — обязательная одежда: точные `ThingDef` (определения предметов).
- `apparelTags` — теги одежды: случайный выбор внутри класса.
- `apparelMoney` — бюджет на одежду.
- `weaponMoney` — бюджет на оружие.
- `apparelColor` — цвет одежды.
- `favoriteColor` — «любимый» цвет пешки.
- `ignoreIdeoApparelColors` — игнорировать цвета идеологии при подборе одежды.
- `weaponTags` — ванильные теги оружия (таблица ниже).

### 2.2. Ванильные теги оружия (проверено по 1.6)

| Тег | Расшифровка тега | Что выдаёт |
|-----|------------------|-----------|
| `SimpleGun` — «простое огнестрельное» | базовые пистолеты | revolver, autopistol |
| `ShortShots` — «короткий выстрел» | пистолеты-пулемёты и дробовики | machine pistol, pump shotgun, chain shotgun |
| `AssaultRifle` — «штурмовая винтовка» | штурмовые винтовки | assault rifle, hellcat rifle |
| `IndustrialGunAdvanced` — «продвинутое индустриальное» | широкий класс | assault rifle, heavy SMG, LMG, hellcat |
| `SniperRifle` — «снайперская винтовка» | дальний бой | sniper rifle |
| `GunHeavy` — «тяжёлое оружие» | тяжёлое | minigun, beam repeater |
| `Minigun` — «миниган» | только миниган | minigun |
| `SpacerGun` — «космическое оружие» | энергетика | charge rifle, charge lance |
| `GunSingleUse` — «одноразовое оружие» | ракетницы | doomsday / triple rocket |
| `GrenadeDestructive` — «разрушительные гранаты» | осколочные/зажигательные | frag, molotov |
| `GrenadeEMP` — «ЭМИ-гранаты» | против техники | EMP grenades |
| `GrenadeSmoke` — «дымовые гранаты» | дым | smoke launcher |
| `GrenadeTox` — «токсичные гранаты» | яд | tox grenades |
| `NeolithicRangedBasic` — «неолит: дальнее базовое» | луки начальные | short bow |
| `NeolithicRangedDecent` — «неолит: дальнее хорошее» | луки средние | recurve bow |
| `NeolithicRangedHeavy` — «неолит: дальнее тяжёлое» | луки тяжёлые | greatbow |
| `NeolithicMeleeBasic` — «неолит: ближнее базовое» | дубина/нож | club, knife |
| `NeolithicMeleeDecent` — «неолит: ближнее хорошее» | иква | ikwa |
| `NeolithicMeleeAdvanced` — «неолит: ближнее продвинутое» | копьё | spear |
| `MedievalMeleeBasic` — «средневековое ближнее базовое» | нож | knife |
| `MedievalMeleeDecent` — «средневековое ближнее хорошее» | булава/гладиус/молот | mace, gladius, warhammer |
| `MedievalMeleeAdvanced` — «средневековое ближнее продвинутое» | меч/копьё | longsword, spear |
| `UltratechMelee` — «ультратех-ближнее» | энергомечи | monosword, plasmasword, zeushammer |
| `Bladelink` — «клинковая связь» | персональное оружие | persona-оружие |
| `EltexStaff` — «элтекс-посох» | психофокус | eltex staff |
| `BeamGraserGun` — «лучевой грэйзер» | Biotech-луч | beam graser |
| `WeaponBeamRepeater` — «лучевой повторитель» | Odyssey-луч | beam repeater |
| `HeavyTox` — «тяжёлое токсичное» | Biotech-яд | toxbomb launcher |

### 2.3. Точное оружие через патч тегов

Если нужен конкретный ствол (например, только LMG — ручной пулемёт), а ванильный тег общий — добавляем свой тег патчем:

```xml
<Patch>
  <Operation Class="PatchOperationAdd">                         <!-- операция «добавить» -->
    <xpath>Defs/ThingDef[defName="Gun_LMG"]/weaponTags</xpath>  <!-- путь к тегам LMG -->
    <value>
      <li>STR_LMG</li>                                          <!-- новый тег «пулемёт коммунистов» -->
    </value>
  </Operation>
</Patch>
```

И потом в `PawnKindDef` — определении типа пешки — ссылаемся на `STR_LMG`.

### 2.4. Поля FactionDef (реальные, 1.6)

`FactionDef` — определение фракции:

```xml
<FactionDef>
  <defName>Faction_STR</defName>                        <!-- уникальное имя фракции -->
  <label>Союз Трудовых Республик</label>                <!-- название в игре -->
  <pawnSingular>коммунист</pawnSingular>                <!-- пешка в единственном числе -->
  <pawnsPlural>коммунисты</pawnsPlural>                 <!-- пешки во множественном числе -->
  <categoryTag>Outlander</categoryTag>                  <!-- категория: Outlander = торговля/нейтрал, Pirate = всегда враждебны -->
  <listOrderPriority>100</listOrderPriority>            <!-- порядок в списках -->
  <settlementGenerationWeight>1</settlementGenerationWeight> <!-- вес генерации поселений -->
  <requiredCountAtGameStart>0</requiredCountAtGameStart>     <!-- 0 = игрок выбирает при генерации мира -->
  <maxConfigurableAtWorldCreation>1</maxConfigurableAtWorldCreation> <!-- максимум таких фракций в мире -->
  <configurationListOrderPriority>100</configurationListOrderPriority> <!-- порядок в меню создания мира -->
  <canSiege>true</canSiege>                             <!-- может устраивать осады -->
  <canStageAttacks>true</canStageAttacks>               <!-- может готовить атаки -->
  <leaderTitle>председатель</leaderTitle>               <!-- титул лидера -->
  <techLevel>Industrial</techLevel>                     <!-- технологический уровень -->
  <factionIconPath>World/WorldObjects/Expanding/Town</factionIconPath> <!-- путь к иконке -->
  <factionNameMaker>NamerFactionOutlander</factionNameMaker>    <!-- генератор имени фракции -->
  <settlementNameMaker>NamerSettlementOutlander</settlementNameMaker> <!-- генератор имени поселения -->
  <allowedCultures><li>Rustican</li></allowedCultures>  <!-- разрешённые культуры -->
  <colorSpectrum>                                       <!-- цветовой спектр фракции -->
    <li>(0.75, 0.12, 0.10)</li>                         <!-- красный -->
    <li>(0.55, 0.05, 0.05)</li>                         <!-- тёмно-красный -->
  </colorSpectrum>
  <disallowedMemes>                                     <!-- запрещённые мемы -->
    <li MayRequire="Ludeon.RimWorld.Ideology">Cannibal</li> <!-- каннибализм запрещён -->
  </disallowedMemes>
  <structureMemeWeights>                                <!-- веса структурных мемов -->
    <Structure_Ideological MayRequire="Ludeon.RimWorld.Ideology">10</Structure_Ideological>
  </structureMemeWeights>
  <xenotypeSet>...</xenotypeSet>                        <!-- набор ксенотипов (Biotech) -->
  <backstoryFilters>...</backstoryFilters>              <!-- фильтры предысторий -->
  <caravanTraderKinds><li>Caravan_Outlander_BulkGoods</li></caravanTraderKinds> <!-- караванные торговцы -->
  <visitorTraderKinds><li>Visitor_Outlander_Standard</li></visitorTraderKinds>  <!-- визитёры-торговцы -->
  <baseTraderKinds><li>Base_Outlander_Standard</li></baseTraderKinds>           <!-- торговцы базы -->
  <allowedArrivalTemperatureRange>-40~45</allowedArrivalTemperatureRange>      <!-- допустимые температуры -->
  <raidLootMaker>OutlanderRaidLootMaker</raidLootMaker> <!-- генератор лута рейдов -->
  <maxPawnCostPerTotalPointsCurve>...</maxPawnCostPerTotalPointsCurve> <!-- кривая стоимости пешек -->
  <pawnGroupMakers>...</pawnGroupMakers>                <!-- генераторы групп пешек -->
</FactionDef>
```

### 2.5. Важно: отношения между фракциями

В ванильном `FactionDef` **нет** матрицы «кто с кем дружит». Стартовые отношения генерируются случайно. Чтобы задать политическую карту из этого документа, нужен C#:

- `WorldComponent` — мировой компонент (или Harmony-патч после `FactionManager` — менеджера фракций), который проходит по всем фракциям и выставляет `FactionRelation` — отношение фракций по таблице.
- Это делается на Этапе 3.

### 2.6. Идеология

Идеология фракции задаётся через:

- `structureMemeWeights` — веса структурных мемов;
- `disallowedMemes` — запрещённые мемы;
- `IdeoPresetDef` — пресет идеологии (папка `Defs/PreconfiguredIdeos/` — предустановленные идеологии).

Мемы — `MemeDef` (определение мема), прецепты — `PreceptDef` (определение прецепта).

---

## 3. Фракции

---

### 3.1. №1 — Союз Трудовых Республик (Коммунисты)

**defName:** `Faction_STR` — определение фракции коммунистов
**Лор:** индустриальная федерация трудовых республик. Заводы, шахты, всеобщая мобилизация. Верят в равенство, дисциплину и «общее дело».

**Идеология**
- Мемы:
  - `Collectivist` — коллективизм
  - `Loyalist` — лоялизм (верность группе)
- Structure: `Structure_Ideological` — идеологическая структура (власть идеи)
- Прецепты:
  - `Charity_Essential` — благотворительность обязательна
  - `Slavery_Abhorrent` — рабство отвратительно
  - `OrganUse_Abhorrent` — торговля органами отвратительна
  - `DrugUse_Prohibited` — наркотики запрещены
  - `Execution_RespectedIfGuilty` — казнь уважается, если виновен
- Лидер: «председатель»

**Одежда (ваниль)**
- Рядовой:
  - `Apparel_CollarShirt` — рубашка на пуговицах
  - `Apparel_Pants` — штаны
  - `Apparel_Duster` — длинный плащ
  - `Apparel_Tuque` — зимняя шапка
- Броня:
  - `Apparel_FlakVest` — бронежилет
  - `Apparel_FlakJacket` — бронекуртка
  - `Apparel_FlakPants` — бронештаны
  - `Apparel_SimpleHelmet` — простой шлем
  - `Apparel_AdvancedHelmet` — флак-шлем (стальной)
- Офицер: `Apparel_AuthorityCap` — фуражка власти (Ideology)

**Оружие**
- Ополчение: `SimpleGun` — простое огнестрельное, `NeolithicMeleeBasic` — неолитическое ближнее (дубина/нож)
- Линия: `AssaultRifle` — штурмовые винтовки
- Поддержка: `STR_LMG` — патч-тег на `Gun_LMG` — ручной пулемёт
- Гренадёр: `GrenadeDestructive` — разрушительные гранаты
- Офицер: `ShortShots` — короткоствольное

**PawnKind'ы** (типы пешек): `STR_Militia` — ополченец, `STR_Rifleman` — стрелок, `STR_MG` — пулемётчик, `STR_Grenadier` — гренадёр, `STR_Officer` — офицер, `STR_Trader` — торговец

**Рейды:** массовая пехота, сапёры. `canSiege=true` — может осаждать, `maxPawns` ~80 — максимум пешек. Тактика — давление числом.

**Торговля:** сырьё, еда, компоненты. Покупают медикаменты и оружие.

**Фишка:** «Пятилетка» — требуют произвести N ресурсов за срок; выполнил — дешёвые поставки и защита, провалил — падение духа и штраф к отношениям.

**Отношения:** +Китай, +Венера; −Монополисты, −Европа, −США, −Анархисты, −Россия.

**Цвет:** красный `(0.75, 0.12, 0.10)`

---

### 3.2. №2 — Вольные Коммуны (Анархисты)

**defName:** `Faction_FreeCommunes` — определение фракции анархистов
**Лор:** россыпь независимых коммун и банд. Никакой центральной власти: у каждого свой «закон». Живут баррикадами, взаимопомощью и чёрным рынком.

**Идеология**
- Мемы:
  - `Individualist` — индивидуализм
  - `Raider` — рейдерство
- Structure: `Structure_Ideological` — идеологическая структура
- Прецепты:
  - `Slavery_Abhorrent` — рабство отвратительно
  - `Execution_Abhorrent` — казни отвратительны
  - `DrugUse_MedicalOrSocial` — наркотики только медицински/социально
  - `Charity_Worthwhile` — благотворительность полезна
  - `AutonomousWeapons_Disapproved` — автономное оружие не одобряется
- Лидера нет (лидер = «говорящий», не управляет)

**Одежда**
- `Apparel_BasicShirt` — футболка, `Apparel_Pants` — штаны, `Apparel_Jacket` — куртка, `Apparel_Duster` — длинный плащ
- Маски: `Apparel_ClothMask` — тканевая маска, `Apparel_HatHood` — капюшон
- Головное: `Apparel_CowboyHat` — ковбойская шляпа, `Apparel_Flophat` — мягкая шляпа
- Броня: `Apparel_FlakVest` — бронежилет, `Apparel_SimpleHelmet` — простой шлем, иногда `Apparel_PlateArmor` — пластинчатая броня (самодельная)

**Оружие**
- `SimpleGun` — простое огнестрельное, `ShortShots` — короткоствольное
- `GrenadeDestructive` — разрушительные гранаты (молотов/фраг)
- Ближний бой: `NeolithicMeleeBasic` — неолитическое базовое, `MedievalMeleeDecent` — средневековое хорошее
- Элита: `AssaultRifle` — штурмовые винтовки

**PawnKind'ы:** `FC_Militia` — ополченец, `FC_Gunner` — стрелок, `FC_Bomber` — бомбист, `FC_Brawler` — драчун, `FC_Trader` — торговец

**Рейды:** мелкие, частые, хаотичные. Сапёры, засады. `canSiege=false` — без осад.

**Торговля:** чёрный рынок — наркотики, оружие, скрап. Покупают еду и медикаменты.

**Фишка:** «Раскол» — фракция периодически делится на банды; отношения скачут, лидерство нестабильно.

**Отношения:** −все авторитарные; +Венера; −Монополисты; −Европа; −Россия; 0 США; −Китай.

**Цвет:** чёрный/серый `(0.15, 0.15, 0.15)`

---

### 3.3. №3 — Консорциум (Монополисты)

**defName:** `Faction_Consortium` — определение фракции монополистов
**Лор:** транснациональный картель. Всё — контракт, всё — цена. Наёмные армии, элитные аугментации, лучшие торговцы в регионе.

**Идеология**
- Мемы:
  - `Individualist` — индивидуализм
  - `HighLife` — «сладкая жизнь» (гедонизм)
  - `Transhumanist` — трансгуманизм
- Structure: `Structure_Ideological` — идеологическая структура
- Прецепты:
  - `Slavery_Acceptable` — рабство допустимо
  - `OrganUse_Acceptable` — торговля органами допустима
  - `DrugUse_Essential` — наркотики необходимы
  - `Execution_DontCare` — казни безразличны
- Лидер: «директор»

**Одежда**
- Костюм: `Apparel_ShirtRuffle` — парадная рубашка с жабо, `Apparel_VestRoyal` — парадный жилет, `Apparel_HatTop` — цилиндр, `Apparel_BowlerHat` — котелок, `Apparel_Duster` — длинный плащ, `Apparel_Corset` — корсет
- Охрана: `Apparel_ArmorRecon` — разведывательная броня + `Apparel_ArmorHelmetRecon` — шлем разведброни
- Элита: `Apparel_PowerArmor` — морская (силовая) броня + `Apparel_PowerArmorHelmet` — шлем силовой брони + `Apparel_Gunlink` — модуль оружейной связи
- Утилита: `Apparel_ShieldBelt` — поясной щит, `Apparel_PackJump` — прыжковый ранец

**Оружие**
- `SpacerGun` — космическое оружие (charge rifle/lance)
- `SniperRifle` — снайперское, `AssaultRifle` — штурмовое
- `UltratechMelee` — ультратех-ближнее, `Bladelink` — персональное оружие (элитные дуэлянты)
- `GrenadeDestructive` — разрушительные гранаты, `GrenadeEMP` — ЭМИ-гранаты

**PawnKind'ы:** `CON_Executive` — директор, `CON_Guard` — охрана, `CON_Marksman` — снайпер, `CON_CyberGuard` — кибер-гвардия, `CON_Duelist` — дуэлянт, `CON_Trader` — торговец

**Рейды:** точные, высокотехнологичные, наёмники. `canSiege=true` — может осаждать. Дроп-поды.

**Торговля:** оружие, компоненты, медикаменты, импланты. Покупают искусство и серебро.

**Фишка:** «Контракт» — скупают излишки по хорошей цене; не выполнил условия — «поглощение» (враждебный рейд + потеря торговли).

**Отношения:** +США, +Европа, 0 Китай; −Коммунисты, −Анархисты, −Халифат, −Венера (смертельно).

**Цвет:** золотой `(0.85, 0.70, 0.20)`

---

### 3.4. №4 — Северная Директория (Россия)

**defName:** `Faction_NorthernDirectorate` — определение фракции России
**Лор:** националистическое государство-наследник. Культ «исторических земель», сильная армия, недоверие к чужакам. Зима, броня, артиллерия.

**Идеология**
- Мемы:
  - `Supremacist` — превосходство (власть «лучших»)
  - `Loyalist` — лоялизм
- Structure: `Structure_Ideological` — идеологическая структура (опционально `Structure_OriginChristian` — христианское происхождение)
- Прецепты:
  - `Execution_RespectedIfGuilty` — казнь уважается, если виновен
  - `DrugUse_Prohibited` — наркотики запрещены
  - `Slavery_Disapproved` — рабство не одобряется
  - `Charity_Worthwhile` — благотворительность полезна
- Лидер: «директор»

**Одежда**
- `Apparel_Parka` — парка (зимняя куртка), `Apparel_Tuque` — зимняя шапка, `Apparel_CollarShirt` — рубашка на пуговицах, `Apparel_Pants` — штаны
- Броня: `Apparel_FlakVest` — бронежилет, `Apparel_FlakJacket` — бронекуртка, `Apparel_FlakPants` — бронештаны, `Apparel_AdvancedHelmet` — флак-шлем
- Офицер: `Apparel_AuthorityCap` — фуражка власти, `Apparel_Beret` — берет
- Элита: `Apparel_ArmorRecon` — разведывательная броня (ограниченно)

**Оружие**
- Призыв: `SimpleGun` — простое огнестрельное
- Линия: `AssaultRifle` — штурмовые винтовки
- Поддержка: `ND_LMG` — патч-тег на `Gun_LMG` — ручной пулемёт
- Снайпер: `SniperRifle` — снайперское
- Ракетчик (редко): `GunSingleUse` — одноразовые ракетницы
- Гренадёр: `GrenadeDestructive` — разрушительные гранаты

**PawnKind'ы:** `ND_Conscript` — призывник, `ND_Rifleman` — стрелок, `ND_MG` — пулемётчик, `ND_Sniper` — снайпер, `ND_Officer` — офицер, `ND_Trader` — торговец

**Рейды:** большие волны призывников, осады и артиллерия. `canSiege=true` — может осаждать, `maxPawns` ~100.

**Торговля:** сырьё, топливо (chemfuel — химтопливо), оружие. Покупают еду и медикаменты.

**Фишка:** «Мобилизация» — волны дешёвых призывников; со временем качество растёт.

**Отношения:** −США, −Европа, −Китай, −Анархисты; 0 Коммунисты (идеологический спор), 0 Халифат, 0 Венера, 0 Монополисты.

**Цвет:** стальной синий `(0.20, 0.30, 0.55)`

---

### 3.5. №5 — Выжженные Штаты (США после ядерного катаклизма)

**defName:** `Faction_BurnedStates` — определение постъядерных США
**Лор:** страны больше нет — есть убежища, руины и радио. Выжившие собирают пре-военный лут, торгуют слухами и держатся за остатки порядка.

**Идеология**
- Мемы:
  - `Individualist` — индивидуализм
  - `Loyalist` — лоялизм
- Structure: `Structure_Ideological` — идеологическая структура
- Прецепты:
  - `Charity_Important` — благотворительность важна
  - `Slavery_Abhorrent` — рабство отвратительно
  - `Cannibalism_Abhorrent` — каннибализм отвратителен
  - `DrugUse_MedicalOrSocial` — наркотики медицински/социально
- Лидер: «шериф» / «смотритель убежища»

**Ксенотипы (Biotech):** высокий шанс `Waster` — «пустошник» (радиационная адаптация)

**Одежда**
- `Apparel_Duster` — длинный плащ, `Apparel_Jacket` — куртка, `Apparel_Pants` — штаны, `Apparel_BasicShirt` — футболка
- Защита от радиации: `Apparel_GasMask` — противогаз (Biotech), `Apparel_ClothMask` — тканевая маска
- Броня: `Apparel_FlakVest` — бронежилет, `Apparel_SimpleHelmet` — простой шлем
- Учёный убежища: `Apparel_LabCoat` — лабораторный халат (Anomaly)

**Оружие**
- `SimpleGun` — простое огнестрельное, `ShortShots` — короткоствольное (pump shotgun — помповое ружьё)
- `SniperRifle` — снайперское
- Редко: `AssaultRifle` — штурмовое, `GunHeavy` — тяжёлое (minigun — миниган)
- `GrenadeDestructive` — разрушительные гранаты (молотов)
- Ближний бой: `NeolithicMeleeBasic` — неолитическое базовое, `MedievalMeleeDecent` — средневековое хорошее

**PawnKind'ы:** `BS_Scavenger` — мародёр, `BS_Gunner` — стрелок, `BS_Sharpshooter` — снайпер, `BS_Sapper` — сапёр, `BS_VaultGuard` — охранник убежища, `BS_Trader` — торговец

**Рейды:** небольшие банды мародёров, налёты. `canSiege=false` — без осад.

**Торговля:** пре-военные технологии, компоненты, медикаменты, скрап. Покупают еду и топливо.

**Фишка:** «Убежища» — радио-события, тайники с лутом, предупреждения о рейдах.

**Отношения:** −Россия, −Китай; +Европа, +Монополисты, +Венера; 0 Коммунисты, 0 Халифат; −Анархисты.

**Цвет:** выцветший синий `(0.30, 0.40, 0.55)`

---

### 3.6. №6 — Мандат Алгоритма (Китай с ИИ трансгуманизма)

**defName:** `Faction_DigitalMandate` — определение ИИ-Китая
**Лор:** государством управляет ИИ «ДАО». Люди — операторы и «прокси»-тела, армия — дроны и аугментированные солдаты. Холодная война с Венерой: два трансгуманизма, машинный и человеческий.

**Идеология**
- Мемы:
  - `Transhumanist` — трансгуманизм
  - `Collectivist` — коллективизм
- Structure: `Structure_Archist` — архизм (власть «сильнейших»/элиты)
- Прецепты:
  - `Charity_Important` — благотворительность важна
  - `Slavery_Abhorrent` — рабство отвратительно
  - `DrugUse_Prohibited` — наркотики запрещены
  - `Execution_DontCare` — казни безразличны
- Лидер: «ядро» (ИИ-администратор)

**Одежда**
- `Apparel_ArmorRecon` — разведывательная броня + `Apparel_ArmorHelmetRecon` — шлем разведброни
- Элита: `Apparel_PowerArmor` — морская (силовая) броня + `Apparel_PowerArmorHelmet` — шлем силовой брони, `Apparel_ArmorCataphract` — катафрактная броня (Royalty)
- Интерфейсы (Biotech): `Apparel_AirwireHeadset` — гарнитура Airwire (нейроинтерфейс), `Apparel_IntegratorHeadset` — гарнитура интегратора, `Apparel_ArrayHeadset` — гарнитура массива
- Утилита: `Apparel_Gunlink` — модуль оружейной связи, `Apparel_PackJump` — прыжковый ранец
- Орбитальные части: `Apparel_Vacsuit` — вакуумный скафандр (Odyssey)

**Оружие**
- `SpacerGun` — космическое оружие (charge rifle/lance)
- `BeamGraserGun` — лучевой грэйзер (Biotech)
- `WeaponBeamRepeater` — лучевой повторитель (Odyssey)
- `GrenadeEMP` — ЭМИ-гранаты
- Ближний бой: `UltratechMelee` — ультратех-ближнее

**PawnKind'ы:** `DM_Augmented` — аугментированный, `DM_Lancer` — копейщик, `DM_Beam` — лучник, `DM_Elite` — элита, `DM_Trader` — торговец

**Рейды:** точные высокотехнологичные удары, EMP, дроп-поды. `canSiege=true` — может осаждать.

**Торговля:** импланты, компоненты, технологии, медикаменты. Покупают серебро и искусство.

**Фишка:** «Алгоритм» — может перехватывать ваши турели/механоидов (хакерство).

**Отношения:** +Коммунисты; −США, −Венера (холодная война), −Анархисты; 0 Монополисты, 0 Европа, 0 Халифат.

**Цвет:** бирюзовый `(0.10, 0.65, 0.60)`

---

### 3.7. №7 — Халифат Песков

**defName:** `Faction_SandsCaliphate` — определение исламской теократии
**Лор:** теократическая цивилизация пустыни: вера, закон, гостеприимство, суд. Не «банда террористов», а государство с религией — так честнее и безопаснее для Steam. Фанатики — лишь часть общества.

**Идеология**
- Мемы:
  - `Structure_OriginIslamic` — исламское происхождение
  - `Proselytizer` — прозелитизм (распространение веры)
  - `Loyalist` — лоялизм
- Structure: `Structure_TheistEmbodied` — теизм с воплощённым богом (или `Structure_TheistAbstract` — абстрактный теизм)
- Прецепты:
  - `Charity_Essential` — благотворительность обязательна
  - `Cannibalism_Abhorrent` — каннибализм отвратителен
  - `OrganUse_Abhorrent` — торговля органами отвратительна
  - `DrugUse_Prohibited` — наркотики запрещены
  - `Slavery_Abhorrent` — рабство отвратительно
  - `Execution_RespectedIfGuilty` — казнь уважается, если виновен
- Лидер: «халиф» / «имам»

**Одежда**
- `Apparel_TribalA` — племенная одежда, `Apparel_Robe` — мантия/роба, `Apparel_Headwrap` — головная повязка, `Apparel_Broadwrap` — широкий платок, `Apparel_Burka` — бурка/паранджа, `Apparel_Flophat` — мягкая шляпа
- Воин: `Apparel_WarVeil` — боевая вуаль, `Apparel_PlateArmor` — пластинчатая броня (элита), `Apparel_FlakVest` — бронежилет (современные части), `Apparel_SimpleHelmet` — простой шлем

**Оружие**
- Дальний бой: `NeolithicRangedDecent` — неолит: дальнее хорошее (recurve bow — составной лук), `NeolithicRangedHeavy` — неолит: дальнее тяжёлое (greatbow — большой лук)
- Ближний бой: `MedievalMeleeAdvanced` — средневековое продвинутое (spear/longsword — копьё/меч), `MedievalMeleeDecent` — средневековое хорошее (mace/gladius — булава/гладиус)
- Современные: `SimpleGun` — простое огнестрельное, `AssaultRifle` — штурмовое (элита)
- `GrenadeDestructive` — разрушительные гранаты (молотов)

**PawnKind'ы:** `SC_Ansar` — ансар (боец-ополченец), `SC_Warrior` — воин, `SC_Gunner` — стрелок, `SC_Zealot` — фанатик, `SC_Trader` — торговец

**Рейды:** засады, ближний бой, фанатики. `canSiege=false` — без осад. Бонус в пустыне.

**Торговля:** еда, ткани, травы/медикаменты, животные. Покупают оружие.

**Фишка:** «Мученичество» — фанатики не отступают и дают союзникам бонус при смерти.

**Отношения:** −Монополисты (ростовщичество), −Европа (ценности), −Анархисты; +Венера; 0 США, 0 Россия, 0 Китай.

**Цвет:** зелёный/песочный `(0.15, 0.45, 0.20)`

---

### 3.8. №8 — Форум (Тоталитарная Европа)

**defName:** `Faction_EconomicForum` — определение Европейского форума
**Лор:** не страна, а Европейский экономический форум — технократическая корпоратократия с регламентами. Всё измеряется стандартами, всё регулируется комитетами.

**Идеология**
- Мемы:
  - `Supremacist` — превосходство
  - `Loyalist` — лоялизм
  - `Transhumanist` — трансгуманизм
- Structure: `Structure_Archist` — архизм
- Прецепты:
  - `Slavery_Abhorrent` — рабство отвратительно
  - `OrganUse_HorribleNoSell` — органы: нельзя собирать или продавать
  - `DrugUse_MedicalOnly` — наркотики только медицинские
  - `Charity_Important` — благотворительность важна
  - `Execution_Abhorrent` — казни отвратительны
- Лидер: «председатель комитета»

**Одежда**
- Чиновник: `Apparel_ShirtRuffle` — парадная рубашка, `Apparel_VestRoyal` — парадный жилет, `Apparel_Duster` — длинный плащ, `Apparel_Beret` — берет, `Apparel_AuthorityCap` — фуражка власти
- Инспектор: `Apparel_LabCoat` — лабораторный халат (Anomaly) + `Apparel_AuthorityCap` — фуражка власти
- Миротворец: `Apparel_FlakVest` — бронежилет, `Apparel_FlakJacket` — бронекуртка, `Apparel_SimpleHelmet` — простой шлем
- Элита: `Apparel_ArmorRecon` — разведывательная броня + `Apparel_ArmorHelmetRecon` — шлем разведброни

**Оружие**
- `AssaultRifle` — штурмовое, `ShortShots` — короткоствольное
- `SniperRifle` — снайперское
- `GrenadeEMP` — ЭМИ-гранаты, `GrenadeSmoke` — дымовые
- Ближний бой: `MedievalMeleeBasic` — средневековое базовое (дубинка/нож)

**PawnKind'ы:** `EF_Inspector` — инспектор, `EF_Peacekeeper` — миротворец, `EF_Marksman` — снайпер, `EF_Officer` — офицер, `EF_Trader` — торговец

**Рейды:** дисциплинированные, дым/EMP, точные. `canSiege=true` — может осаждать.

**Торговля:** высокие технологии, медикаменты, компоненты. Покупают искусство и серебро.

**Фишка:** «Регламент» — периодически требует соответствия (не рабство, не органы, чистая экология). Выполнил — премии и торговля; забил — санкции/эмбарго/«инспекция».

**Отношения:** +США, +Монополисты; −Россия, −Халифат, −Коммунисты, −Анархисты; 0 Венера, 0 Китай.

**Цвет:** синий ЕС `(0.15, 0.25, 0.60)`

---

### 3.9. №9 — Проект Венера

**defName:** `Faction_VenusProject` — определение утопии Фреско
**Лор:** утопия ресурсной экономики. Не «просто технологии» — полная опека: еда, медицина, защита, жильё, апгрейды. В обмен — отказ от денег и частной собственности.

**Идеология**
- Мемы:
  - `Transhumanist` — трансгуманизм
  - `NaturePrimacy` — примат природы
  - `Proselytizer` — прозелитизм
- Structure: `Structure_Ideological` — идеологическая структура (или `Structure_Archist` — архизм)
- Прецепты:
  - `Charity_Essential` — благотворительность обязательна
  - `Slavery_Abhorrent` — рабство отвратительно
  - `OrganUse_HorribleNoSell` — органы: нельзя собирать или продавать
  - `DrugUse_Prohibited` — наркотики запрещены
  - `TreeCutting_Disapproved` — вырубка деревьев не одобряется
  - `MeatEating_Disapproved` — мясоедение не одобряется
  - `AutonomousWeapons_Disapproved` — автономное оружие не одобряется
- Лидер: «архитектор»

**Одежда**
- `Apparel_Robe` — мантия, `Apparel_ShirtRuffle` — парадная рубашка
- Элита: `Apparel_PsyfocusRobe` — элтекс-мантия, `Apparel_PsyfocusShirt` — элтекс-рубашка, `Apparel_PsyfocusVest` — элтекс-жилет (психофокус)
- Орбита/вакуум: `Apparel_Vacsuit` — вакуумный скафандр (Odyssey)
- Охрана: `Apparel_PowerArmor` — морская (силовая) броня + `Apparel_PowerArmorHelmet` — шлем силовой брони
- Утилита: `Apparel_ShieldBelt` — поясной щит, `Apparel_PackBroadshield` — ранец широкого щита

**Оружие**
- `SpacerGun` — космическое оружие (charge rifle — заряженная винтовка) — только охрана
- `GrenadeEMP` — ЭМИ-гранаты, `GrenadeSmoke` — дымовые
- `EltexStaff` — элтекс-посох
- Редко: `UltratechMelee` — ультратех-ближнее (monosword — моно-меч)

**PawnKind'ы:** `VP_Curator` — куратор, `VP_Guardian` — страж, `VP_Warden` — смотритель, `VP_Architect` — архитектор, `VP_Envoy` — посланник

**Рейды:** почти отсутствуют. Только оборона. `naturalEnemy=false` — не естественный враг, `permanentEnemy=false` — не вечный враг, стартовое отношение высокое.

**Торговля:** еда, медикаменты, компоненты, технологии, импланты. Раздают помощь.

**Фишка:** «Опекун» — снабжает едой, лекарствами, защитой и технологиями, если колония принимает ресурсную экономику (отказ от серебра/роскоши). Иначе постепенно сворачивает помощь.

**Отношения:** +все, кроме Монополистов (−100, смертельная вражда); +Халифат, +Коммунисты, +Анархисты; 0 Европа; −Китай (холодная война).

**Цвет:** белый/бирюзовый `(0.70, 0.95, 0.90)`

---

### 3.10. №10 — Железный Порядок (Фашисты)

**defName:** `Faction_IronOrder` — определение фашистов
**Лор:** милитаристское тоталитарное государство. Культ силы, порядка и вождя; всё подчинено армии. Эмблемы вымышленные — без реальной символики ненависти.

**Идеология**
- Мемы:
  - `Supremacist` — превосходство
  - `Raider` — рейдерство
  - `Loyalist` — лоялизм
- Structure: `Structure_Archist` — архизм
- Прецепты:
  - `Slavery_Acceptable` — рабство допустимо
  - `Execution_Required` — казни обязательны
  - `OrganUse_Acceptable` — торговля органами допустима
  - `DrugUse_Prohibited` — наркотики запрещены
- Лидер: «вождь»

**Одежда**
- `Apparel_FlakVest` — бронежилет, `Apparel_FlakJacket` — бронекуртка, `Apparel_FlakPants` — бронештаны
- `Apparel_SimpleHelmet` — простой шлем, `Apparel_AdvancedHelmet` — флак-шлем
- `Apparel_Duster` — длинный плащ, `Apparel_Jacket` — куртка
- Офицер: `Apparel_AuthorityCap` — фуражка власти, `Apparel_Beret` — берет

**Оружие**
- `AssaultRifle` — штурмовые винтовки
- `ShortShots` — короткоствольное
- `SniperRifle` — снайперское
- `GrenadeDestructive` — разрушительные гранаты (молотов)
- Ближний бой: `MedievalMeleeBasic` — средневековое базовое (дубинка/нож)

**PawnKind'ы:** `IO_Militia` — ополченец, `IO_Stormtrooper` — штурмовик, `IO_Heavy` — пулемётчик, `IO_Officer` — офицер, `IO_Trader` — торговец

**Рейды:** агрессивная пехота, сапёры, не отступают. `canSiege=true` — может осаждать.

**Торговля:** оружие, сырьё. Покупают еду и медикаменты.

**Фишка:** «Железная дисциплина» — не отступают; казни поднимают дух.

**Отношения:** +Россия (напряжённо); 0 Монополисты, 0 Картель, 0 Кроты, 0 Небесные, 0 Патрикратия, 0 Ледниглы; −Анархисты, −Коммунисты, −Община, −Европа, −Венера, −Халифат, −АтомЧереп.

**Цвет:** чёрно-серый `(0.20, 0.20, 0.22)`

---

### 3.11. №11 — Подгорный Народ (Люди кротов)

**defName:** `Faction_MolePeople` — определение пещерного народа
**Лор:** живут в тоннелях и горных пещерах, поверхности не доверяют. Камень, руда, подземные ходы — их дом.

**Идеология**
- Мемы:
  - `Tunneler` — туннельщики (культ подземелья)
  - `Loyalist` — лоялизм
- Structure: `Structure_Ideological` — идеологическая структура
- Прецепты: `DrugUse_Prohibited` — наркотики запрещены, `Slavery_Abhorrent` — рабство отвратительно, `Charity_Worthwhile` — благотворительность полезна (плюс прецепты мема `Tunneler` — туннельщики)
- Лидер: «старший»

**Одежда**
- `Apparel_Duster` — длинный плащ, `Apparel_Jacket` — куртка, `Apparel_Pants` — штаны
- `Apparel_HatHood` — капюшон
- Броня: `Apparel_FlakVest` — бронежилет, `Apparel_SimpleHelmet` — простой шлем

**Оружие**
- `NeolithicMeleeAdvanced` — неолитическое продвинутое (spear — копьё)
- `NeolithicMeleeDestructive` — неолитическое разрушительное (breach axe — пробивной топор)
- `NeolithicMeleeBasic` — неолитическое базовое (club/knife — дубина/нож)
- `SimpleGun` — простое огнестрельное
- `GrenadeDestructive` — разрушительные гранаты

**PawnKind'ы:** `MP_Digger` — копатель, `MP_Warrior` — воин, `MP_Gunner` — стрелок, `MP_Tunneler` — туннельщик-сапёр, `MP_Trader` — торговец

**Рейды:** подкопы, засады из тоннелей. `canSiege=false` — без осад; вместо этого сапёры.

**Торговля:** руда, камень, компоненты. Покупают еду и медикаменты.

**Фишка:** «Подземный ход» — рейды приходят через подкопы; обычная осада против них не работает.

**Отношения:** +Ледниглы, +Венера; −АтомЧереп; 0 остальные.

**Цвет:** каменно-коричневый `(0.35, 0.28, 0.20)`

---

### 3.12. №12 — Небесный Народ

**defName:** `Faction_Skyfolk` — определение жителей летающих островов
**Лор:** живут на парящих островах (мод Sky Islands). На землю спускаются за товаром, а в бою — на дроп-подах и глайдерах. Считают себя выше «нижних».

**Идеология**
- Мемы:
  - `Shipborn` — «рождённые кораблём» (Odyssey)
  - `Loyalist` — лоялизм
- Structure: `Structure_Ideological` — идеологическая структура
- Прецепты: `Charity_Important` — благотворительность важна, `Slavery_Abhorrent` — рабство отвратительно, `DrugUse_Prohibited` — наркотики запрещены
- Лидер: «капитан»

**Одежда**
- `Apparel_Vacsuit` — вакуумный скафандр (Odyssey)
- `Apparel_ArmorRecon` — разведывательная броня + `Apparel_ArmorHelmetRecon` — шлем разведброни
- `Apparel_PackJump` — прыжковый ранец
- `Apparel_Gunlink` — модуль оружейной связи
- `Apparel_ShieldBelt` — поясной щит
- `Apparel_ShirtRuffle` — парадная рубашка

**Оружие**
- `SpacerGun` — космическое оружие (charge rifle/lance)
- `WeaponBeamRepeater` — лучевой повторитель (Odyssey)
- `GrenadeEMP` — ЭМИ-гранаты
- `UltratechMelee` — ультратех-ближнее

**PawnKind'ы:** `SF_Skydancer` — небесный танцор, `SF_Guard` — страж, `SF_Marksman` — стрелок, `SF_Captain` — капитан, `SF_Trader` — торговец

**Рейды:** воздушные/дроп-под рейды, быстрые налёты. `canSiege=false` — без осад.

**Торговля:** высокие технологии, компоненты, медикаменты. Покупают еду и серебро.

**Фишка:** «Небесный десант» — рейды приходят по воздуху; поселения на небесном слое (нужен патч мира Sky Islands).

**Отношения:** +Венера, +Китай, +Европа; −АтомЧереп; 0 остальные.

**Цвет:** небесно-голубой `(0.55, 0.80, 0.95)`

**Зависимость:** мод `metalocif.skyislands` — Sky Islands. Нужно патчить `Avatar_SkyIslandsLayer` — слой небесных островов (`settlementsPer100kTiles` — поселений на 100k клеток) и тестировать генерацию поселений на слое.

---

### 3.13. №13 — Община (Евреи)

**defName:** `Faction_JewishCommunity` — определение еврейской общины
**Лор:** диаспора-община: вера, учёность, взаимопомощь, торговля. Держатся вместе, помогают своим и чужим, ценят знание и договор.

**Идеология**
- Мемы:
  - `Loyalist` — лоялизм
- Structure: `AM_Structure_Jewish` — еврейское происхождение (Alpha Memes; `MayRequire="sarg.alphamemes"`; задаёт синагогу и раввина)
- Прецепты:
  - `Charity_Essential` — благотворительность обязательна
  - `DrugUse_Prohibited` — наркотики запрещены
  - `Slavery_Abhorrent` — рабство отвратительно
  - `OrganUse_Abhorrent` — торговля органами отвратительна
  - `Execution_RespectedIfGuilty` — казнь уважается, если виновен
- Лидер: «раввин» / «реббе» (задаётся мемом)

**Одежда**
- `Apparel_Robe` — мантия, `Apparel_CollarShirt` — рубашка на пуговицах, `Apparel_Duster` — длинный плащ, `Apparel_Pants` — штаны
- `Apparel_BowlerHat` — котелок, `Apparel_HatLadies` — дамская шляпа
- `Apparel_ShirtRuffle` — парадная рубашка, `Apparel_VestRoyal` — парадный жилет
- Стража: `Apparel_FlakVest` — бронежилет, `Apparel_SimpleHelmet` — простой шлем

**Оружие**
- `SimpleGun` — простое огнестрельное
- `ShortShots` — короткоствольное
- `NeolithicMeleeBasic` — неолитическое базовое (knife/club — нож/дубина)
- Элита: `AssaultRifle` — штурмовые винтовки

**PawnKind'ы:** `JC_Scholar` — учёный, `JC_Guard` — страж, `JC_Militia` — ополченец, `JC_Rabbi` — раввин, `JC_Trader` — торговец

**Рейды:** оборонительные, небольшие. `canSiege=false` — без осад.

**Торговля:** медикаменты, книги, еда, ткани. Покупают серебро и компоненты.

**Фишка:** «Община» — взаимопомощь, образование, высокое стартовое отношение; помогают союзникам.

**Отношения:** +Венера, +США, +Европа; −Железный Порядок, −АтомЧереп; 0 Халифат, 0 Россия, 0 остальные.

**Цвет:** сине-белый `(0.25, 0.45, 0.80)`

**Зависимость:** мод `sarg.alphamemes` — Alpha Memes. Без него фракция должна отключаться (через `MayRequire`) или использовать `Structure_Ideological` — идеологическую структуру как запасную.

---

### 3.14. №14 — Атомный Череп

**defName:** `Faction_AtomSkull` — определение культа конца света
**Лор:** культ конца света. Хаос, радиация, смерть — очищение планеты. Считают, что жизнь должна быть уничтожена, и служат этому всем, что у них есть.

**Идеология**
- Мемы:
  - `Inhuman` — бесчеловечность (Anomaly)
  - `Raider` — рейдерство
  - `Ritualist` — ритуализм (Anomaly)
- Structure: `Structure_Ideological` — идеологическая структура
- Прецепты:
  - `Cannibalism_Acceptable` — каннибализм допустим
  - `Execution_Required` — казни обязательны
  - `OrganUse_Acceptable` — торговля органами допустима
  - `DrugUse_Essential` — наркотики необходимы
- Лидер: «пророк»

**Одежда**
- `Apparel_GasMask` — противогаз (Biotech)
- `Apparel_CultistMask` — ритуальная маска (Anomaly), `Apparel_CeremonialCultistMask` — церемониальный капюшон (Anomaly)
- `Apparel_FlakVest` — бронежилет, `Apparel_SimpleHelmet` — простой шлем

**Оружие**
- `Flamethrower` — огнемёт (тег на `Gun_Incinerator` — зажигатель, Anomaly)
- `GrenadeDestructive` — разрушительные гранаты (molotov — молотов)
- `GrenadeTox` — токсичные гранаты (Biotech)
- `GunSingleUse` — одноразовые ракетницы (doomsday — «Судный день»)
- Редко: `Apparel_ShardPsychicInsanityLance` — осколковое копьё безумия (Anomaly)

**PawnKind'ы:** `AS_Zealot` — фанатик, `AS_Burner` — поджигатель, `AS_Tox` — токсичник, `AS_Rocket` — ракетчик, `AS_Prophet` — пророк

**Рейды:** огонь, яд, смертники, не отступают. `permanentEnemy=true` — вечный враг, `maxPawns` высокий.

**Торговля:** нет — вечный враг всех.

**Фишка:** «Судный день» — ядерные/радиационные события; цель — уничтожить всё живое; атакует всех без исключения.

**Отношения:** −все (вечный враг).

**Цвет:** костяной/чёрный `(0.85, 0.85, 0.80)`

**Зависимость:** мод Anomaly — для мемов `Inhuman`/`Ritualist` и снаряжения. Без Anomaly — запасной вариант `Raider` + `Cannibal`.

---

### 3.15. №15 — Патрикратия

**defName:** `Faction_Patricracy` — определение поселения клонов
**Лор:** поселения, где живут клоны одного Патриарха. Один лик, одна воля, одна цель. Смерть лидера ничего не меняет — на его место встаёт следующий клон.

**Идеология**
- Мемы:
  - `Supremacist` — превосходство
  - `Loyalist` — лоялизм
  - `Transhumanist` — трансгуманизм
- Structure: `Structure_Archist` — архизм
- Прецепты:
  - `Slavery_Acceptable` — рабство допустимо
  - `Execution_Required` — казни обязательны
  - `OrganUse_Acceptable` — торговля органами допустима
  - `DrugUse_Prohibited` — наркотики запрещены
- Лидер: «патриарх»

**Одежда** (все клоны одеты одинаково)
- `Apparel_CollarShirt` — рубашка на пуговицах, `Apparel_Pants` — штаны, `Apparel_Duster` — длинный плащ
- `Apparel_FlakVest` — бронежилет, `Apparel_SimpleHelmet` — простой шлем
- Офицер: `Apparel_AuthorityCap` — фуражка власти

**Оружие**
- `AssaultRifle` — штурмовые винтовки
- `ShortShots` — короткоствольное
- `PC_LMG` — патч-тег на `Gun_LMG` — ручной пулемёт
- `SniperRifle` — снайперское

**PawnKind'ы:** `PC_Clone` — клон, `PC_CloneHeavy` — тяжёлый клон, `PC_CloneOfficer` — офицер-клон, `PC_Patriarch` — патриарх, `PC_Trader` — торговец

**Рейды:** дисциплинированные одинаковые солдаты. `canSiege=true` — может осаждать.

**Торговля:** рабочая сила, компоненты. Покупают медикаменты.

**Фишка:** «Один лик» — все пешки выглядят одинаково; лидер заменяется клоном; работают инкубаторы клонов.

**Отношения:** +Монополисты, +Китай; −Анархисты, −АтомЧереп; 0 Венера, 0 остальные.

**Цвет:** бледно-серый `(0.70, 0.70, 0.72)`

**Реализация:** кастомный `XenotypeDef` — ксенотип клонов (Biotech) + одинаковые имена через `RulePackDef` — генератор имён. Настоящее клонирование (инкубаторы, замена лидера) — C#.

---

### 3.16. №16 — Картель

**defName:** `Faction_Cartel` — определение картеля
**Лор:** Бразилия, которую захватил картель. Фавелы, наркотики, взятки, дешёвое оружие. Власть принадлежит тому, у кого больше товара и людей.

**Идеология**
- Мемы:
  - `HighLife` — «сладкая жизнь» (гедонизм)
  - `Raider` — рейдерство
  - `Individualist` — индивидуализм
- Structure: `Structure_Ideological` — идеологическая структура
- Прецепты:
  - `DrugUse_Essential` — наркотики необходимы
  - `Slavery_Acceptable` — рабство допустимо
  - `OrganUse_Acceptable` — торговля органами допустима
  - `Execution_DontCare` — казни безразличны
- Лидер: «босс»

**Одежда**
- `Apparel_Duster` — длинный плащ, `Apparel_Jacket` — куртка, `Apparel_BasicShirt` — футболка, `Apparel_Pants` — штаны
- `Apparel_CowboyHat` — ковбойская шляпа, `Apparel_Flophat` — мягкая шляпа
- `Apparel_ClothMask` — тканевая маска
- Броня: `Apparel_FlakVest` — бронежилет, `Apparel_SimpleHelmet` — простой шлем

**Оружие**
- `ShortShots` — короткоствольное (machine pistol — пистолет-пулемёт, pump shotgun — помповое ружьё)
- `SimpleGun` — простое огнестрельное
- `AssaultRifle` — штурмовые винтовки
- `GrenadeDestructive` — разрушительные гранаты (молотов)
- Ближний бой: `MedievalMeleeDecent` — средневековое хорошее (gladius — мачете-гладиус), `NeolithicMeleeBasic` — неолитическое базовое

**PawnKind'ы:** `CT_Soldier` — солдат, `CT_Gunner` — стрелок, `CT_Enforcer` — вышибала, `CT_Boss` — босс, `CT_Trader` — торговец

**Рейды:** уличные банды, налёты, сапёры. `canSiege=false` — без осад.

**Торговля:** наркотики, оружие, дешёвые товары. Покупают серебро и медикаменты.

**Фишка:** «Товар» — торговля наркотиками; взятки снижают частоту рейдов; «крыша» для союзников.

**Отношения:** +Анархисты, +Монополисты; −Европа, −АтомЧереп; 0 остальные.

**Цвет:** зелёно-жёлтый `(0.20, 0.55, 0.20)`

---

### 3.17. №17 — Ледниглы

**defName:** `Faction_IceNeedles` — определение полярной фракции
**Лор:** живут только на полярных шапках — там холодно, пусто и безопасно. Охотники, изоляционисты, знают лёд лучше, чем кто-либо.

**Идеология**
- Мемы:
  - `Loyalist` — лоялизм
  - `Individualist` — индивидуализм
- Structure: `Structure_Ideological` — идеологическая структура
- Прецепты:
  - `DrugUse_Prohibited` — наркотики запрещены
  - `Slavery_Abhorrent` — рабство отвратительно
  - `Charity_Important` — благотворительность важна
- Лидер: «старшина»

**Одежда**
- `Apparel_Parka` — парка (зимняя куртка), `Apparel_Tuque` — зимняя шапка, `Apparel_Duster` — длинный плащ
- Броня: `Apparel_FlakVest` — бронежилет, `Apparel_SimpleHelmet` — простой шлем
- Цвет формы: белый/ледяной

**Оружие**
- `BoltAction` — патч-тег на `Gun_BoltActionRifle` — магазинная винтовка (в ванили у неё нет тега, поэтому добавляем свой)
- `SimpleGun` — простое огнестрельное
- `SniperRifle` — снайперское
- `GrenadeDestructive` — разрушительные гранаты (молотов)
- Ближний бой: `NeolithicMeleeBasic` — неолитическое базовое (knife — нож)

**PawnKind'ы:** `IN_Hunter` — охотник, `IN_Sharpshooter` — снайпер, `IN_Warrior` — воин, `IN_Scout` — разведчик, `IN_Trader` — торговец

**Рейды:** зимние налёты, маскировка, быстрые удары. `canSiege=false` — без осад.

**Торговля:** меха, мясо, еда. Покупают медикаменты и компоненты.

**Фишка:** «Полярная ночь» — холодоустойчивость, базы только на ледяных шапках; зимой рейды опаснее.

**Отношения:** +Кроты, +Венера; −АтомЧереп; 0 остальные.

**Цвет:** ледяной бело-голубой `(0.80, 0.90, 0.95)`

**Реализация:** ванильный `FactionDef` не умеет ограничивать биом — нужен C#/worldgen-патч, чтобы поселения появлялись только на полярных шапках.

---

### 3.18. №18 — Кенозисы

**defName:** `Faction_Kenoses` — определение фракции «кенозисов» (`kenosis` — кенозис, `kenoses` — кенозисы, `of kenoses` — кенозисов)
**Лор:** милитаристское движение, которое силой пытается объединить всё человечество в **одно эго** — единую волю, единое сознание, единое «я» человечества. Отдельный человек для них — лишь осколок, который нужно слить с целым. Ведут непрерывные завоевательные войны и «ассимилируют» покорённых: пленные и захваченные поселения постепенно принимают их идеологию. Название происходит от греческого «кенозис» (самоопустошение) — в их учении это отказ от личного «я» ради единого эго.

**Идеология**
- Мемы (ровно 4, через `forcedMemes`):
  - `Structure_OriginChristian` — христианское происхождение (DLC Ideology; заменяет `VME_Structure_Authoritarianism`). Даёт 1 божество, церковь (worship room) и обязательный праздничный ритуал с рождественской ёлкой (`DateRitualConsumable` / `ChristmasTree`). Отдельного мема «Christian» в DLC нет — используется именно эта структура.
  - `VME_Gestalt` — гештальт (Vanilla Ideology Expanded — Memes and Structures)
  - `VME_HardcoreIndustrialism` — жёсткий индустриализм (VIE — Memes and Structures)
  - `AM_Monastic` — монашество/аскетизм (Alpha Memes; ближайшая замена отсутствующему мему «Christian», даёт `forcedTrait=Ascetic`)
- Прецепты: `requiredPreceptsOnly=true` + `disallowedPrecepts` → `VME_Mood_Shared`, `VME_DumbLabor_Exalted`, `DrugUse_Prohibited`. Прецептов `Execution_Required` / `Slavery_Acceptable` и ролей при этом нет; ритуал с рождественской ёлкой приходит от `Structure_OriginChristian` (проверить при генерации идеологии).
- Лидер: «единый голос» (EN «the Voice»): пешка `KN_Voice` с `factionLeader=true` и `fixedLeaderKinds`, титул из культуры `Kenotic` (`LeaderTitleMaker_Kenotic`, `r_leaderTitle->the Voice` / RU «единый голос»), `FactionDef.leaderTitle` — запасной вариант.

**Одежда**
- Ванильная база: `Apparel_CollarShirt` — рубашка на пуговицах, `Apparel_Pants` — штаны, `Apparel_Duster` — длинный плащ, `Apparel_FlakVest` — бронежилет, `Apparel_FlakJacket` — бронекуртка, `Apparel_SimpleHelmet` — простой шлем, `Apparel_AdvancedHelmet` — флак-шлем; офицер/лидер — `Apparel_AuthorityCap` — фуражка власти.
- Дополнительно: Vanilla Apparel Expanded + Vanilla Apparel Expanded - Accessories — повседневная одежда, головные уборы и аксессуары по слотам, без конфликтов слоёв.
- Цвет формы: **бежевый RGB `(185, 170, 145)` → `(0.73, 0.67, 0.57)`** у всех пешек, включая офицеров и лидера. Для различия подразделений допускаются близкие оттенки бежевого, но не другие цвета. Цвет фракции и иконки — тот же бежевый.

**Оружие**
- Ванильные теги: `AssaultRifle`, `ShortShots`, `SniperRifle`, `GrenadeDestructive`, `SpacerGun` (элита), `MedievalMeleeBasic` (ближний бой).
- `KEN_LMG` — патч-тег на `Gun_LMG` — ручной пулемёт (нет в ванили, добавляется патчем).
- Vanilla Weapons Expanded (база), Heavy Weapons, Grenades, Bioferrite — огнемёты, ракетницы/ПТРК, гранатомёты, гранаты, биоферритное оружие (конкретные defName и теги сверять с установленными модами).

**Подразделения (PawnKind'ы)**
- `KN_Conscript` — призывник
- `KN_Legionary` — легионер
- `KN_Heavy` — пулемётчик (`KEN_LMG`)
- `KN_Flamethrower` — огнемётчик (VWE Heavy Weapons)
- `KN_Rocket` — ракетчик / ПТРК (VWE Heavy Weapons)
- `KN_Grenadier` — гранатомётчик (VWE Grenades / Heavy Weapons)
- `KN_Marksman` — снайпер (`SniperRifle`)
- `KN_Sapper` — сапёр (взрывчатка/гранаты VWE Grenades)
- `KN_Medic` — медик
- `KN_Assimilator` — ассимилятор (обращение пленных, высокий Social/Intellectual)
- `KN_Officer` — офицер (элита, `SpacerGun`, `Apparel_AuthorityCap`)
- `KN_Trader` — торговец
- `KN_Voice` — единый голос (лидер; элита, `SpacerGun`, `Apparel_AuthorityCap`)
- `KN_Melee` — рукопашник (мечи/ножи/щиты)
- `KN_MegaSoldier` — мега-солдат (почти бессмертный: 30% урона, быстрая регенерация)

**Рейды: база + модификаторы**
- Базовые типы (10 видов, вес при выборе; случайный рейд может комбинировать 2, реже 3 базовых типа — шанс комбинации растёт с очками, тяжёлые базы ограничены):
  - 1 Разведка боем — 18
  - 2 Мобилизационная волна — 22
  - 3 Линейный штурм — 20
  - 4 Пулемётная завеса — 13
  - 10 Ассимиляторский рейд — 12
  - 16 Артиллерия — 8 (сначала артобстрел, затем наземное наступление с артиллерийскими машинами VVE Udar/Burya/Scytheman и фортификациями; VVE_Toad в наземных пулах не используется)
  - 17 Вертолёты — 7 (Cherokee/Mosquito/Louie — высадка и атаки с воздуха)
  - 18 Танки — 7 (Roadkill/Bulldog/Marshal/Badger/Paladin; порог 800 очков; + Bunsen при #5; пулемётная поддержка при сочетании с базой 4)
  - 19 «Тяп-ляп» — 14 (конвой Hermano/Springbok/BangBus/Dirtbike/Prowler/Traveller/Mule/Wagon/BigRig/Nomad/Lightning + машины сторонних модов)
  - 20 Укреплённый плацдарм — 9 (укрепрайон в 25–40 клетках от контура колонии: сапёры строят окопы/колючку/мешки/турели с фолбэком на ваниль, гарнизон держит плацдарм, отдельная группа штурмует колонию)
- Модификаторы (16 видов, вес):
  - 5 Огнемётная зачистка — 12
  - 6 Ракетный залп — 8 (сначала обстрел, затем наземное наступление)
  - 7 Гранатомётный налёт — 12
  - 8 Сапёрный подрыв — 11
  - 9 Снайперский отстрел — 11
  - 11 Офицерская гвардия — 8
  - 12 Ночной налёт — 12
  - 13 Мототехника — 8 (VVE-техника VRF: Snatcher/Tango/Roadrunner/Charley/Wisent/Highwayman/Prowler/Dirtbike/BangBus)
  - 14 Броня — 4 (VVE-танки: Roadkill/Bulldog/Badger/Paladin/Marshal/Highwayman; порог 800 очков)
  - 15 Ракетно-артиллерийский удар — 3 (IRBM + наземная волна)
  - 24 Десант — 5 (1–3 вылета самолётов слева направо с парашютным десантом: Warbird/Smuggler/Frog + самолёты Alpha Early Flight; Handley Page при «Много»+ сбрасывает 50 солдат; Toad — штурмовой пролёт; самолёты не спавнятся стоящими в центре)
  - 25 Вода — 5 (Trawler/Dinghy)
  - 26 Ракетный залп РСЗО — 5 (Scytheman/Burya/Udar/Goliath; сначала залпы, затем наступление)
  - 27 Химики — 4 (`KN_ChemTrooper`: противогаз Biotech, `Gun_ToxbombLauncher`/`Weapon_GrenadeTox`, тег `KEN_Tox`; мультипликатор «Химики» 2–8; отложенные токс-обстрелы `Bullet_Shell_Tox`/`Shell_Toxic` по окраинам, погода `ToxRain` + условие `NoxiousHaze` разом на 6–12 ч)
  - 28 ЭМИ-бойцы — 5 (`KN_EMP`: `Gun_EmpLauncher`/`Weapon_GrenadeEMP`, тег `KEN_EMP`; мультипликатор «ЭМИ-бойцы» 2–6; залпы `Bullet_Shell_EMP` по мехам/турелям. Выпадает только если у игрока на карте есть мехи/роботы (`RaceProps.IsMechanoid`), в тест-меню заблокирован с ошибкой `NO_ROBOTS`)
  - 29 Звери — 6 (1–2 вида озверевших животных из пула Warg, Boomalope, Wolf_Great, Toxalope, Gorilla, Mastodon, Tiger, Alligator + редкая стая Thrumbo 1–3; спавн у края, manhunter, мультипликатор «Звери» 6–20)
- Все 36 машин VVE (база + Upgrades + Tier 3) задействованы; выбор по пулам с весами по тиру: Tier 1 ×1.4, Tier 2 ×1.15, Tier 3 ×1.0 (±20% по стоимости).
- Совмещение: каждый рейд = 1–3 базовых типа + **2–5 разных модификаторов**. Шанс числа модификаторов: 2 — 35%, 3 — 30%, 4 — 20%, 5 — 15%. Модификаторы выбираются последовательным взвешенным выбором (без перебора 2^n), без повторений, с учётом ограничений ниже.
- Система ограничений и синергий:
  - «Тяжёлые» модификаторы (6 Ракетный залп, 13 Мототехника, 14 Броня, 15 Ракетно-артиллерийский удар, 24 Десант, 26 Ракетный залп РСЗО) — не более 2 в одном рейде; их шанс растёт с очками рейда. Тяжёлые базовые типы (16–18) — не более 2 в комбинации. Для 14 и базы 18 порог — 800 очков рейда (настраивается). #27/#28/#29 — лёгкие модификаторы (лимит тяжёлых на них не распространяется). #28 дополнительно требует мехов/роботов игрока на карте.
  - 12 Ночной налёт переводит атаку в ночь и повышает шанс выпадения 8 Сапёрный подрыв и 9 Снайперский отстрел в 1.5 раза.
  - 13 Мототехника и 14 Броня взаимоисключающие: если выпали оба, остаётся 14 как усиленный бронерейд.
  - 6 Ракетный залп + 15 Ракетно-артиллерийский удар + 26 Ракетный залп РСЗО объединяются в один обстрел (без двойного).
  - 15 Ракетно-артиллерийский удар доступен при наличии ракетной шахты у фракции; кулдаун 24 игровых часа на цель.
  - Последовательность «бомбардировка → наступление»: #6, #15, #26 и база 16 сначала шлют письмо-предупреждение и ведут обстрел; наземное наступление стартует после последнего снаряда + пауза 15–30 с. Вылеты авиации (#24, вертолёты базы 17) при отложенном рейде также начинаются только с фазы штурма.
  - 14 Броня, 13 Мототехника, базы 16–19, 24–26 — техника Vehicle Framework (VVE) под управлением Vehicle Raid Framework.
  - Новые подразделения: `KN_Melee` (мечи/ножи/щиты) и `KN_MegaSoldier` (почти бессмертный: 30% получаемого урона и быстрая регенерация).
- Мультипликаторы рейда (тест-меню и «Авто» в случайных рейдах): пешки, танки/броня, мототехника, ракетно-артиллерийский залп, повторы залпа, снайперы, огнемётчики, гранатомётчики, тяп-ляп, лодки, десант, ракетчики, ракеты в залпе, вертолёты, артиллерия, ближний бой, мега-солдаты, химики, ЭМИ-бойцы, звери.
- Не отступают, пленных стараются не убивать, а «сливать» в единое эго. `canSiege=true`.
- Реализация: C#-компонент (генерация рейда/патч Harmony + кастомные Def'ы с весами).

**Доработка рейдов (раунд 2, C#):**
- **Спавн с края и IRBM по окраинам:** наземные силы выходят со случайного края карты (`ForceEdgeWalkIn`, `anchor = parms.spawnCenter`, fallback — входная клетка края); IRBM даёт залп 2–4 ракет только по окраинам колонии (кольцо снаружи застройки, разные сектора, `KenosesStrikeTargets.FindOutskirtsCells/TryFindStrikeCell`), без `SelectImpactCell` и `map.Center`; скриптовый обстрел `ProcessStrikes` также бьёт по окраинам.
- **Цвет техники:** `KenosesVehiclePainter` — авиация, лодки и `VVE_Bunsen` всегда бежевые `(185,170,145)`; обычные наземные машины получают случайный цвет из 7 (бежевый + бледно-голубой, бледно-красный, бледно-зелёный, бледно-чёрный, бледно-белый, бледно-жёлтый).
- **Авиация (`KenosesAirSupport`, `KenosesFlyoverThing`, ThingDef `KenosesFlyover`):** самолёты (`VVE_Warbird`, `VVE_Smuggler`, `VVE_Frog`, `VVE_Toad` + самолёты Alpha Early Flight) летят слева направо через карту: транспортные сбрасывают десант (`DropPodUtility.DropThingsNear`, Handley Page — 50 при «Много»+), `Toad` — штурмовой пролёт, затем исчезают за правым краем; вертолёты (`VVE_Cherokee`, `VVE_Louie`, `VVE_Mosquito`, `JAHV_Avenger` при «Много»+) летят с края колонны, у колонии высаживают пехоту, садятся и остаются как `VehiclePawn` (бежевый, VRF-лорд), а если места нет — улетают. `#24 Десант` = 1–3 вылета с парашютным десантом вместо стоящих самолётов; вылеты при отложенном рейде начинаются с фазы штурма; `VVE_Toad` убран из наземных пулов `Artillery`/`RocketSalvo`.
- **Хим #27 / ЭМИ #28 (`KenosesRaidSpecials.cs`, `KenosesWorldComp`):** отложенные залпы `Bullet_Shell_Tox`/`Bullet_Shell_EMP` по окраинам (ЭМИ — по мехам/турелям) с фолбэком на взрыв; `ToxRain` удерживается 6–12 ч и запускается вместе с условием `NoxiousHaze`; проверка роботов — `KenosesRobots.PlayerHasRobots` (`map.mapPawns.PawnsInFaction(Faction.OfPlayer)` + `RaceProps.IsMechanoid`).
- **Плацдарм #20 (`KenosesFoothold`, `LordJob_KenosesFoothold`, `LordToil_KenosesFoothold`):** место в 25–40 клетках от контура колонии на стороне подхода; сапёры ставят фреймы (`VFES_Trench`, `VFES_BarbedWire`, `FT_Sandbag`/`Sandbags`, `Barricade`, `VFES_Turret_Minigun`/`Turret_MiniTurret` — первый доступный деф) и достраивают их (`JobDefOf.FinishFrame`); гарнизон обороняет плацдарм (`LordToil_DefendPoint`), отдельные отряды из основной волны штурмуют колонию.
- **Звери #29 (`KenosesBeasts`):** 1–2 вида за рейд из пула Warg, Boomalope, Wolf_Great, Toxalope, Gorilla, Mastodon, Tiger, Alligator + редкий Thrumbo (шанс 15%, 1–3), спавн у края, `MentalStateDefOf.Manhunter`.
- **Огнемётная зачистка #5 (`KenosesArson` + Harmony-префикс `JobGiver_AIFightEnemy.TryGiveJob`):** пока рейд активен (5 ч), `KN_Flamethrower` в приоритете получает `JobDefOf.AttackStatic` по деревьям (приоритет 0, ближайшее с линией огня), затем по кустам/посевам (приоритет 1) в радиусе оружия; без целей — обычный бой.

**Торговля:** оружие, медикаменты, техника. Покупают еду и компоненты.

**Трёхуровневая система поселений и экспансия (C#)**
- **Уровень 1 — столицы и города:** Custom Base Framework (планы Metropolis / City / Modern City / Modern Village; для Кенозисов — свои планы/куски). В городах размещаются: ракетные шахты InterRim Ballistic Missile, укрепления, бункеры и турели (Fortification Industrial, Citadel, Nuclear Dawn, Frontier, Fortified Features Framework, Vanilla Furniture Expanded - Security), техника и депо (Vehicle Framework, Vanilla Vehicles Expanded + Upgrades + Tier 3), склады и лут.
- **Уровень 2 — провинции:** Vanilla Base Generation Expanded (более бедные и простые поселения). **10 провинций крепятся к СТОЛИЦЕ**, а не к 5 городам.
- **Уровень 3 — низшие аванпосты:** собственные `WorldObjectDef`-типы (32 типа: 13 базовых VOE + 12 VOE Additional Outposts, включая Biotech/Ideology/Odyssey-варианты, + 7 VOE Factory Add-On; класс `WorldObject_KenosesOutpost : MapParent`) с существующими VOE-текстурами (`WorldObjects/Outpost*`); VOE остаётся жёсткой зависимостью. **25 аванпостов вокруг каждого города** (при полной схеме суммарно около 150 аванпостов). Аванпосты существуют на карте мира, показывают свой тип в осмотре и штурмуются караваном (карта `Base_Faction` генерируется при входе).
- **Совместимость CBF и VBE:** оба патчат генерацию фракционных баз, поэтому тиры разводятся C#-роутером (`WorldObjectDef` / геншаги): город и столица → CBF, провинция → VBE, аванпост → отдельный `WorldObjectDef` на основе контента VOE.
- **Иконки тиров:** разные существующие текстуры модов в одном цвете фракции (столица/город/провинция — `World/WorldObjects/CBF/CBF_Metropolis/CBF_City/CBF_Village`; типы аванпостов — `WorldObjects/Outpost*` из VOE); собственных сгенерированных PNG нет.
- **Перманентная вражда:** `Faction_Kenoses` — `naturalEnemy=true`, `permanentEnemy=true`; фракция сразу и навсегда враждебна игроку, рейды приходят именно от кенозисов.
- **Экспансия в реальном времени (C#-компонент, значения — константы в коде):**
  - **при генерации мира — только 1 столица и 3–5 городов вокруг неё;**
  - новая (2-я и далее) столица строится раз в 6 игровых часов **в любом месте мира** (в Арктике, джунглях и т.п.) — экспансия в другие регионы идёт не вокруг старой столицы, а от новой столицы;
  - вокруг каждой столицы строятся 5 городов, к каждой столице крепятся 10 провинций, вокруг каждого города — 25 низших аванпостов (суммарно ~150 на столицу);
  - города строятся с прежней задержкой 0.5–3 ч; провинции — через 6–18 игровых часов каждая; аванпосты — первый через 3–9 ч, далее по одному каждые 2–6 ч; древние руины появляются через 12–36 ч после родительского города/провинции (очередь `pendingRuins` сохраняется в сейв);
  - таймеры экспансии (включая Rooms) взводятся лениво на первом игровом тике (`ProgramState.Playing`), а не в `FinalizeInit`/worldgen, поэтому отсчёт идёт от реального старта игры.
- **Ancient urban ruins** — руины и декор вокруг городов и провинций (отложенный спавн через 12–36 игровых часов после основания).
- **Rooms (бекрумс, ОПЦИОНАЛЬНО):** если мод Rooms установлен, Кенозисы получают доступ через портал и могут основывать поселения в слое Rooms (экспансия там стартует через 4–6 игровых часов после начала игры); без мода всё работает как обычно (слой просто не добавляется).

**Фишка:** «Единое эго» — захваченные в плен пешки и поселения со временем обращаются в идеологию кенозисов и переходят на их сторону; рейды приходят скоординированными волнами; фракция постоянно расширяется по трёхуровневой схеме (столицы → города → провинции → аванпосты).

**Отношения:** +Китай (близки по коллективизму), +Патрикратия («один лик — одна воля»); −Анархисты, −Монополисты, −США, −Картель, −АтомЧереп; 0 Коммунисты, Россия, Халифат, Европа, Венера, Железный Порядок, Кроты, Небесные, Община, Ледниглы.

**Цвет:** бежевый RGB `(185, 170, 145)` → `(0.73, 0.67, 0.57)`

**Локализация:** RU — «Кенозисы» (кенозис, кенозисы, кенозисов); EN — «Kenoses» (kenosis, kenoses, of kenoses).

**Зависимости (обязательные — `modDependencies` + `loadAfter`; Rooms — опционально):**
- Core и фреймворки: `vlad.factionsofideologies.core`, `brrainz.harmony`, `OskarPotocki.VanillaFactionsExpanded.Core`
- DLC: `Ludeon.RimWorld.Ideology` (Structure_OriginChristian, идеология), `Ludeon.RimWorld.Anomaly` (VWE Bioferrite)
- Идеология: `VanillaExpanded.VMemesE` (VIE — Memes and Structures), `Sarg.AlphaMemes`
- Оружие и одежда: `VanillaExpanded.VWE`, `VanillaExpanded.VWEHW`, `VanillaExpanded.VWEG`, `VanillaExpanded.VWEBF`, `VanillaExpanded.VAPPE`, `VanillaExpanded.VAEAccessories`
- Поселения: `EvilEyeGuy.CustomBaseFramework`, `XMB.AncientUrbanrUins.MO`, `VanillaExpanded.BaseGeneration`, `vanillaexpanded.outposts`, `MrHydralisk.VOEAdditionalOutposts`, `Scorpio.VOEFactory`
- Опционально (только `loadAfter`, без `modDependencies`): `arsiy.rooms` (Rooms / бекрумс — при наличии мода Кенозисы основывают колонии в слое YellowRooms; без мода интеграция молча отключается)
- Техника и рейды: `SmashPhil.VehicleFramework`, `OskarPotocki.VanillaVehiclesExpanded`, `OskarPotocki.VanillaVehiclesExpandedUpgrades`, `OskarPotocki.VanillaVehiclesExpandedTier3`, `HT.LUNARTIKA`, `gabrieel1482.raidvehicleframework`, `kazepsi.irbm`
- Укрепления: `Aoba.Fortress.Industrial`, `Aoba.Fortress.Industrial.Citadel`, `Aoba.Fortress.Industrial.NuclearDawn`, `Aoba.Fortress.Frontier`, `AOBA.Framework`, `VanillaExpanded.VFESecurity`

**Реализация:** XML-ядро (фракция, пешки, идеология, культура, локализация) + C#-сборка Harmony в `Assemblies/`: рейды «база + модификаторы», тиры поселений и роутинг CBF/VBE, экспансия по таймерам, опциональная интеграция Rooms (включается автоматически при наличии мода); проверка совместимости CBF и VBE в игре.

---

## 4. Политическая карта

### Союзы / дружба
- Коммунисты ↔ Китай
- США ↔ Европа
- США ↔ Монополисты
- Халифат ↔ Венера
- Коммунисты ↔ Венера
- Анархисты ↔ Венера

### Вражда
- Россия ↔ США, Европа, Китай
- Монополисты ↔ Коммунисты, Анархисты, Халифат, **Венера**
- Европа ↔ Халифат, Коммунисты, Анархисты, Россия
- Китай ↔ США, Венера, Анархисты
- Анархисты ↔ все авторитарные

### Нейтралитет
- Халифат ↔ США, Россия, Китай
- Россия ↔ Коммунисты, Монополисты
- Европа ↔ Китай, Венера

### Новые фракции (10–18)
- **Железный Порядок:** +Россия (напряжённо); −Анархисты, Коммунисты, Община, Европа, Венера, Халифат, АтомЧереп.
- **Подгорный Народ:** +Ледниглы, +Венера; −АтомЧереп.
- **Небесный Народ:** +Венера, +Китай, +Европа; −АтомЧереп.
- **Община:** +Венера, +США, +Европа; −Железный Порядок, −АтомЧереп.
- **Атомный Череп:** −все (вечный враг).
- **Патрикратия:** +Монополисты, +Китай; −Анархисты, −АтомЧереп.
- **Картель:** +Анархисты, +Монополисты; −Европа, −АтомЧереп.
- **Ледниглы:** +Кроты, +Венера; −АтомЧереп.
- **Кенозисы:** +Китай, +Патрикратия; −Анархисты, −Монополисты, −США, −Картель, −АтомЧереп.

---

## 5. Кто с кем воюет на старте (для C#)

```csharp
// Псевдокод WorldComponent — мирового компонента
foreach (var pair in relations) {
    factionA.SetRelationDirect(factionB, pair.goodwill, false);
}
```

Матрица задаётся таблицей `(defA, defB, goodwill)`:
- `Faction_STR` — коммунисты ↔ `Faction_DigitalMandate` — ИИ-Китай = +40
- `Faction_STR` — коммунисты ↔ `Faction_Consortium` — монополисты = −80
- `Faction_Consortium` — монополисты ↔ `Faction_VenusProject` — Венера = −100
- и т.д. (полная таблица — в разделе 4).

---

## 6. Структура проекта: отдельный мод на каждую фракцию

**Правило:** каждая фракция — самостоятельный мод со своим `About/About.xml`. Общая логика (матрица отношений, C#, общие утилиты) — в `0_Core`.

### 6.1. Общая схема

```
FactionsOfIdeologies/
│
├─ 0_Core/                              — ОБЩИЙ мод-фреймворк (зависимость для всех)
│  ├─ About/
│  │  └─ About.xml                      — манифест мода (packageId, зависимости)
│  ├─ Defs/
│  │  └─ FactionRelations/
│  │     └─ RelationsMatrix.xml         — таблица отношений (данные)
│  ├─ Source/                           — исходники C#
│  │  └─ FactionRelationsWorldComponent.cs — мировой компонент отношений
│  └─ Languages/
│     ├─ English/Keyed/Core.xml         — английская локализация
│     └─ Russian/Keyed/Core.xml         — русская локализация
│
├─ Faction_STR/                         — мод «Коммунисты»
│  ├─ About/About.xml                   — манифест мода
│  ├─ Defs/
│  │  ├─ FactionDefs/Faction_STR.xml    — определение фракции
│  │  ├─ PawnKindDefs/PawnKinds_STR.xml — типы пешек
│  │  ├─ PreconfiguredIdeos/Ideo_STR.xml — пресет идеологии
│  │  └─ RulePackDefs/Namer_STR.xml     — генератор имён
│  ├─ Patches/WeaponTags_STR.xml        — патч тегов оружия
│  ├─ Textures/UI/FactionIcons/STR.png  — иконка фракции
│  └─ Languages/
│     ├─ English/Keyed/STR.xml          — английская локализация
│     └─ Russian/Keyed/STR.xml          — русская локализация
│
├─ Faction_FreeCommunes/                — мод «Анархисты»
├─ Faction_Consortium/                  — мод «Монополисты»
├─ Faction_NorthernDirectorate/         — мод «Россия»
├─ Faction_BurnedStates/                — мод «США»
├─ Faction_DigitalMandate/              — мод «Китай»
├─ Faction_SandsCaliphate/              — мод «Халифат»
├─ Faction_EconomicForum/               — мод «Европа»
├─ Faction_VenusProject/                — мод «Венера»
├─ Faction_IronOrder/                   — мод «Фашисты»
├─ Faction_MolePeople/                  — мод «Кроты»
├─ Faction_Skyfolk/                     — мод «Небесные люди»
├─ Faction_JewishCommunity/             — мод «Община»
├─ Faction_AtomSkull/                   — мод «Атомный Череп»
├─ Faction_Patricracy/                  — мод «Патрикратия»
├─ Faction_Cartel/                      — мод «Картель»
├─ Faction_IceNeedles/                  — мод «Ледниглы»
└─ Faction_Kenoses/                     — мод «Кенозисы»
```

### 6.2. Что означает каждая папка/файл

- `About/` — папка метаданных мода.
- `About/About.xml` — манифест мода: `packageId`, название, автор, версия, зависимости.
- `Defs/` — папка определений (XML-контент).
- `Defs/FactionDefs/` — определения фракций.
- `Defs/PawnKindDefs/` — определения типов пешек.
- `Defs/PreconfiguredIdeos/` — предустановленные идеологии.
- `Defs/RulePackDefs/` — генераторы имён (фракций, поселений, пешек).
- `Patches/` — XML-патчи ванильных дефов.
- `Patches/WeaponTags_STR.xml` — патч, добавляющий тег `STR_LMG` к `Gun_LMG`.
- `Textures/` — папка текстур.
- `Textures/UI/FactionIcons/` — иконки фракций.
- `Languages/` — папка локализации.
- `Languages/English/Keyed/` — английские строки (Keyed — «ключевые» строки).
- `Languages/Russian/Keyed/` — русские строки.
- `Source/` — исходники C# (компилируются в `.dll`).
- `0_Core` — префикс `0_` гарантирует загрузку раньше фракций.

### 6.3. Пример About.xml

```xml
<?xml version="1.0" encoding="utf-8"?>
<ModMetaData>
  <packageId>yourname.faction.str</packageId>          <!-- уникальный ID мода -->
  <name>Factions: Союз Трудовых Республик</name>        <!-- название в списке модов -->
  <author>Твоё имя</author>                            <!-- автор -->
  <description>Фракция коммунистов.</description>      <!-- описание -->
  <supportedVersions>
    <li>1.6</li>                                       <!-- поддерживаемая версия игры -->
  </supportedVersions>
  <modDependencies>
    <li>
      <packageId>yourname.factions.core</packageId>    <!-- зависимость от Core -->
      <displayName>Factions Core</displayName>         <!-- отображаемое имя зависимости -->
    </li>
  </modDependencies>
  <loadAfter>
    <li>yourname.factions.core</li>                    <!-- грузиться после Core -->
  </loadAfter>
</ModMetaData>
```

### 6.4. Как Core узнаёт, какие фракции установлены

Core не должен падать, если, например, мод «Венера» не установлен. Поэтому:

1. В Core лежит таблица отношений по `defName` — именам фракций.
2. `WorldComponent` — мировой компонент — при генерации мира проходит по `Find.World.factionManager.AllFactions` — всем фракциям мира.
3. Если обе фракции из пары существуют — выставляет отношение; если нет — пропускает.
4. Никаких жёстких ссылок на классы других модов.

---

## 7. План работ

### Этап 0 — Core
1. `About/About.xml` — манифест.
2. `RelationsMatrix.xml` — таблица отношений.
3. `FactionRelationsWorldComponent.cs` — применение матрицы (C#).

### Этап 1 — пилотная фракция
1. `Faction_STR` — полный мод: `FactionDef`, `PawnKindDef` ×6, `IdeoPresetDef`, патч тегов, локализация.
2. Тест в игре: генерация мира, рейд, торговля, идеология.

### Этап 2 — остальные 17 фракций
Копируем структуру `Faction_STR` и заполняем по разделам 3.2–3.18.

### Этап 3 — C# и фишки
1. Матрица отношений (Core).
2. Уникальные инциденты: «Пятилетка», «Контракт», «Раскол», «Мобилизация», «Убежища», «Алгоритм», «Мученичество», «Регламент», «Опекун», «Железная дисциплина», «Подземный ход», «Небесный десант», «Община», «Судный день», «Один лик», «Товар», «Полярная ночь», «Единое эго».
3. Конфиг количества фракций (5–6 из 18).

### Этап 4 — арт и полировка
1. Иконки фракций 128×128.
2. Портреты лидеров (из имеющихся картинок).
3. Балансировка `combatPower` — боевой силы, `maxPawns` — максимума пешек, `weaponMoney` — бюджета оружия.

---

## 8. Важные оговорки

1. **Steam-политика:** реальные страны и религии — только в сатирическом/вымышленном ключе, без карикатур на народы. Халифат — государство с верой, а не «террористы».
2. **Водяные знаки** на сгенерированных портретах нужно убрать перед публикацией.
3. **Пропорции портретов** рассказчиков/фракций — ~2:1, картинки 16:9 надо подрезать.
4. **Отношения** между NPC-фракциями в ванили случайны — без C# политическая карта не заработает.
5. **Каждый мод отдельный:** игрок сможет поставить только нужные фракции; Core обязателен.
6. **Alpha Memes (`sarg.alphamemes`):** нужен для фракции «Община» (`AM_Structure_Jewish`). Без него — отключение через `MayRequire` или запасная `Structure_Ideological`.
7. **Sky Islands (`metalocif.skyislands`):** нужен для «Небесного Народа». Слой `Avatar_SkyIslandsLayer` по умолчанию без поселений — нужно патчить `settlementsPer100kTiles` и тестировать генерацию; иначе фракция живёт «на земле» и только рейдит по воздуху.
8. **Полярные базы «Ледниглов»:** ванильный `FactionDef` не умеет ограничивать биом — нужен C#/worldgen-патч для поселений только на ледяных шапках.
9. **Фашисты и Община:** без реальных символов ненависти и без карикатур; эмблемы и названия — вымышленные. Это важно и для Steam-политики, и просто по-человечески.
10. **Атомный Череп** — `permanentEnemy=true` (вечный враг): в ванили это гарантирует вражду с игроком, а вражду со всеми NPC выставляет Core через C#. Это осознанное исключение из политической карты.
11. **Кенозисы:** «кенозис» — реальный религиозный/философский термин (самоопустошение); в моде он используется как название вымышленного милитаристского движения, без связи с реальными конфессиями. EN-название — «Kenoses», формы: kenosis / kenoses / of kenoses.
