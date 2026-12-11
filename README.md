# Factions of Ideologies

Моды фракций для RimWorld 1.6.4871. Сейчас готовы общий каркас, **Консорциум** (монополисты), **Вольные Коммуны** (анархисты), **Проект Венера** (утопия ресурсной экономики) и **Ледниглы** (полярные охотники).

## Что лежит в папке

```
0_Core/                  — общий мод-фреймворк (обязательная зависимость)
  About/About.xml
  Data/RelationsMatrix.xml   — политическая карта, данные для C# (Этап 3)
  README.md

Faction_Consortium/      — мод фракции «Консорциум»
  About/About.xml
  Defs/
    FactionDefs/Faction_Consortium.xml    — фракция + лут рейдов
    PawnKindDefs/PawnKinds_Consortium.xml — 7 типов пешек
    RulePackDefs/Namers_Consortium.xml    — корпоративные имена
    PreconfiguredIdeos/Ideo_Consortium.xml— пресет идеологии для игрока
  Languages/Russian/DefInjected/          — русская локализация

Faction_FreeCommunes/    — мод фракции «Вольные Коммуны»
  About/About.xml
  Defs/
    FactionDefs/Faction_FreeCommunes.xml    — фракция + лут рейдов
    PawnKindDefs/PawnKinds_FreeCommunes.xml — 6 типов пешек
    RulePackDefs/Namers_FreeCommunes.xml    — имена коммун и стоянок
  Patches/
    IdeoPrecepts.xml                        — прецепты для мемов Individualist/Raider
  Languages/Russian/DefInjected/            — русская локализация

Faction_VenusProject/    — мод фракции «Проект Венера»
  About/About.xml
  Defs/
    FactionDefs/Faction_VenusProject.xml    — фракция + лут рейдов
    PawnKindDefs/PawnKinds_VenusProject.xml — 5 базовых типов + 4 DLC-варианта
    RulePackDefs/Namers_VenusProject.xml    — имена проектов и поселений
  Patches/
    IdeoPrecepts.xml                        — прецепты для мемов Transhumanist/NaturePrimacy/Proselytizer
  Languages/Russian/DefInjected/            — русская локализация

Faction_IceNeedles/      — мод фракции «Ледниглы»
  About/About.xml
  Assemblies/IceNeedles.dll             — Harmony-патч ограничения биомов
  Source/                                — исходник патча (не обязателен для игры)
  Defs/
    FactionDefs/Faction_IceNeedles.xml    — фракция + лут рейдов
    PawnKindDefs/PawnKinds_IceNeedles.xml — 5 типов пешек
    RulePackDefs/Namers_IceNeedles.xml    — полярные имена
  Patches/
    BoltActionTag.xml                     — тег BoltAction для магазинной винтовки
    IdeoPrecepts.xml                      — привязка нужных прецептов к мему Loyalist
  Languages/Russian/DefInjected/          — русская локализация

Tools/RwMeta/            — утилита чтения метаданных Assembly-CSharp.dll (не мод)
  Program.cs
  rwmeta.csproj
```

## Установка

1. Скопируйте нужные папки (`0_Core` и моды фракций) в
   `...\Steam\steamapps\common\RimWorld\Mods\`.
2. Включите в списке модов сначала **Factions of Ideologies: Core**, затем
   нужные фракции (**Консорциум**, **Вольные Коммуны**, **Проект Венера**,
   **Ледниглы**). Для Ледниглов также нужен **Harmony** (объявлен зависимостью).
3. Сгенерируйте мир: фракции доступны в списке фракций (по умолчанию не добавлены,
   `requiredCountAtGameStart = 0`).

## Что реализовано у Консорциума

- `FactionDef` на базе ванильного `OutlanderFactionBase`: Spacer, золотой цвет,
  до 1 фракции в мире, осады и подготовленные атаки, торговля, караваны.
- Идеология: `Individualist + HighLife + Transhumanist`, структура
  `Structure_Ideological`, стиль `Techist`, без рабства/казней в прецептах.
- Пешки: директор (лидер), охрана, снайпер, кибергвардия, дуэлянт, торговец, клерк.
- Снаряжение — только ванильные ThingDef'ы: разведброня, силовая броня,
  power armor helmet, bowler hat, duster, flak, charge weapons, monosword/persona weapons.
  Всё DLC-содержимое обёрнуто в `MayRequire`, так что мод не падает без DLC.
  Гендерно-заблокированные `VestRoyal`, `Corset` и `HatTop` из DESIGN.md заменены
  унисекс-комплектом (парадная рубашка + плащ + котелок), чтобы генератор одежды
  не пытался надеть мужской цилиндр на женщину и наоборот.
- Корпоративные генераторы имён фракции и поселений.
- Русская локализация фракции, пешек и пресета идеологии.
- Лут рейдов: серебро, золото, компоненты, медицина, наркотики HighLife.

## Что реализовано у Вольных Коммун

- `FactionDef` на базе `OutlanderFactionBase`: Industrial, чёрно-серый цвет,
  до 1 фракции в мире, **без осад** (`canSiege=false`), подготовленные атаки,
  торговля и чёрный рынок.
- Идеология: `Individualist + Raider`, структура `Structure_Ideological`.
  `requiredMemes` и `allowedMemes` зафиксированы, случайные мемы не добавляются.
- Прецепты: `Slavery_Abhorrent`, `DrugUse_MedicalOrSocial`, `Charity_Worthwhile`,
  `AutonomousWeapons_Disapproved`. `Patches/IdeoPrecepts.xml` привязывает их
  к `Individualist` и снимает конфликт `Slavery_Abhorrent` с мемом `Raider`;
  конкурирующие варианты запрещены в `FactionDef.disallowedPrecepts`.
- **Отклонение от DESIGN.md:** `Execution_Abhorrent` невозможен с мемом `Raider` —
  его `requireOne` требует один из четырёх «рейдерских» вариантов казни. Оставлен
  ближайший по смыслу `Execution_HorribleIfInnocent` («казнить невиновного — ужасно»).
- Пешки: говорящий (лидер без власти), ополченец, стрелок, бомбист, драчун, торговец.
  «Говорящий» добавлен сверх списка DESIGN.md: `FactionDef` нужен `PawnKindDef`
  с `factionLeader=true`, иначе у фракции не будет лидера.
- Снаряжение — только ванильные ThingDef'ы: футболка, штаны, куртка **или** плащ,
  бронежилет, самодельная пластинчатая броня, ковбойская шляпа, капюшон, тканевая
  маска, шапка-флоп (Ideology). Слои одежды не комбинируются конфликтно.
- Оружие — ванильные теги: `SimpleGun`, `ShortShots`, `GrenadeDestructive`,
  `NeolithicMeleeBasic`, `MedievalMeleeDecent`.
- Генераторы имён фракции и коммун.
- Русская локализация фракции и пешек.
- Лут рейдов: серебро, сталь, компоненты, химтопливо, медицина, сухпайки,
  табак, пиво, лёгкие наркотики.
- Отношения с другими фракциями добавлены в `0_Core/Data/RelationsMatrix.xml`.

**Ограничение патча:** `IdeoPrecepts.xml` меняет ванильные `PreceptDef` глобально,
поэтому игрок с мемами `Individualist`/`Raider` тоже увидит открывшиеся варианты.
Строгая изоляция по фракциям потребовала бы C#-генерации идеологии.

## Что реализовано у Проекта Венера

- `FactionDef` на базе `OutlanderFactionBase`: Spacer, белый/бирюзовый цвет,
  до 1 фракции в мире, **без осад и подготовленных атак**, торговля и орбитальные
  караваны. Рейды практически отсутствуют: `raidCommonalityFromPointsCurve`
  сведена почти к нулю, `earliestRaidDays = 120`. Оборона поселений работает.
- Идеология: `Transhumanist + NaturePrimacy + Proselytizer`, структура
  `Structure_Ideological`, стиль `Techist`. `requiredMemes` и `allowedMemes`
  зафиксированы, случайные мемы не добавляются.
- Прецепты DESIGN.md: `Charity_Essential`, `Slavery_Abhorrent`,
  `OrganUse_HorribleNoSell`, `DrugUse_Prohibited`, `TreeCutting_Disapproved`,
  `MeatEating_Disapproved`, `AutonomousWeapons_Disapproved`.
  `Patches/IdeoPrecepts.xml` добавляет `Proselytizer` в `Charity_Essential`
  и `Slavery_Abhorrent`, `Transhumanist` — в `OrganUse_HorribleNoSell`
  и `DrugUse_Prohibited`; `TreeCutting_Disapproved` и
  `AutonomousWeapons_Disapproved` уже привязаны к `NaturePrimacy`,
  а `MeatEating_Disapproved` доступен всем. Конкуренты запрещены в
  `FactionDef.disallowedPrecepts`.
- Дополнительно запрещены казни, каннибализм и рейдерство, а `Research`
  зафиксирован на `Research_VeryFast` — утопия высоких технологий не должна
  случайно получить противоположные прецепты.
- Пешки: архитектор (лидер), куратор, страж, смотритель, посланник.
  DLC-варианты: элтекс-архитектор и парадный посланник (Royalty),
  страж-щитоносец (Royalty), пустотный смотритель (Odyssey).
- Снаряжение — только ванильные ThingDef'ы: роба, парадная рубашка,
  элтекс-рубашка/жилет/мантия, вакуумный скафандр, силовая броня и шлем,
  поясной щит, ранец широкого щита. Слои одежды не комбинируются конфликтно.
- Оружие — ванильные теги: `SpacerGun`, `GrenadeEMP`, `GrenadeSmoke`,
  `EltexStaff` (Royalty), `UltratechMelee`.
- Торговля: bulk goods, exotic и орбитальные караваны; еда, медикаменты,
  компоненты, технологии и импланты.
- Генераторы имён проектов/согласий и поселений-садов.
- Русская локализация фракции и пешек.
- Лут рейдов: серебро, золото, компоненты, медицина, сухпайки, бионические части.
- Отношения с другими фракциями добавлены в `0_Core/Data/RelationsMatrix.xml`.

**Ограничение стартовых отношений:** в `FactionDef` нет поля `startingGoodwill`,
поэтому «высокое стартовое отношение» из DESIGN.md нельзя задать только def'ами.
Пары из `RelationsMatrix.xml` (в т.ч. +40 к союзникам и −100 к Консорциуму)
применит C#-компонент Этапа 3 при генерации мира. До его появления фракция
стартует с нейтральными отношениями, а вражда/дружба набирается событиями.

**DLC-варианты пешек:** целые `PawnKindDef` помечены `MayRequire` на самом
элементе (так делает ванильная Odyssey с `XenotypeDef`), а ссылки на них
в `pawnGroupMakers` — `MayRequire` на `<li>`. Без DLC эти типы просто
не загружаются, и фракция использует базовые варианты. Это единственный
надёжный способ сочетать элтекс-комплект, вакуумный скафандр и базовую
одежду без конфликтов слоёв.

**Ограничение патча:** `IdeoPrecepts.xml` меняет ванильные `PreceptDef`
глобально, поэтому игрок с теми же мемами тоже увидит открывшиеся варианты.
Строгая изоляция по фракциям потребовала бы C#-генерации идеологии.
Фишка «Опекун» (снабжение в обмен на отказ от серебра) требует C#-инцидентов
и пока не реализована.

## Что реализовано у Ледниглов

- `FactionDef` на базе `OutlanderFactionBase`: Industrial, ледяной бело-голубой цвет,
  до 1 фракции в мире, без осад (`canSiege=false`), подготовленные атаки, торговля.
- Идеология: `Loyalist + Individualist`, структура `Structure_Ideological`.
  Прецепты `DrugUse_Prohibited`, `Slavery_Abhorrent`, `Charity_Important`:
  два из них привязаны к `Loyalist` патчем, конкурирующие варианты запрещены.
- Пешки: охотник (старшина-лидер), снайпер, воин, разведчик, торговец.
- Снаряжение — только ванильные ThingDef'ы: парка, зимняя шапка, плащ,
  бронежилет, простой шлем, магазинная/снайперская винтовка, нож, гранаты.
  Тег `BoltAction` добавляется патчем, потому что у ванильной магазинной винтовки
  тегов нет.
- Торговля: караваны с мехами/едой, покупка медикаментов и компонентов.
- Русская локализация фракции и пешек.
- Лут рейдов: серебро, пеммикан, сухпайки, медикаменты, компоненты, нейтроамин.
- Отношения с другими фракциями добавлены в `0_Core/Data/RelationsMatrix.xml`.
- **Поселения только на полярных шапках:** Harmony-патч
  `TileFinder.RandomSettlementTileFor` в `Assemblies/IceNeedles.dll` разрешает
  только биомы `IceSheet`, `SeaIce`, `Tundra` и `GlacialPlain` (Odyssey).
  В `FactionDef` дополнительно задана `minSettlementTemperatureChanceCurve`
  как мягкий фолбэк, если патч не загрузится.

**Ограничение:** в уже созданном мире старые поселения Ледниглов не переезжают —
исправление работает при генерации нового мира (или при появлении новых баз).

## Что дальше (по DESIGN.md)

- **Этап 3:** C# `FactionRelationsWorldComponent` в `0_Core`, который читает
  `Data/RelationsMatrix.xml` и применяет отношения между установленными фракциями.
- **Этап 3:** уникальные инциденты Ледниглов.
- **Этап 4:** иконки фракций 128×128 вместо ванильных и портреты лидеров.
- Остальные фракции — по тем же лекалам (следующая по списку — Железный Порядок).

## Проверка

Все XML прошли проверку на well-formedness. Имена полей `FactionDef` / `PawnKindDef` /
`IdeoPresetDef` сверены с ванильными Defs 1.6.4871; все ссылки на одежду, оружие,
торговцев, мемы, стили, культуры и ксенотипы существуют в Core или официальных DLC.
Для Проекта Венера отдельно проверены слои элтекс-комплекта (OnSkin + Middle + Shell),
силовой брони (Middle + Shell), вакуумного скафандра (Middle + Shell + Overhead)
и аксессуаров (Belt).
`Assemblies/IceNeedles.dll` собран под .NET Framework 4.7.2 из `Source/`
(`dotnet build -c Release`); сигнатура `TileFinder.RandomSettlementTileFor`
сверена с `Assembly-CSharp.dll` версии 1.6.4871.

---

# Заметки для следующей сессии

Ниже — то, что сэкономит время при возвращении к проекту.

## Окружение и состояние

- Игра: `C:\Program Files (x86)\Steam\steamapps\common\RimWorld`, версия **1.6.4871**,
  установлены все официальные DLC (Royalty, Ideology, Biotech, Anomaly, Odyssey).
- Рабочая папка: `C:\Users\Влад\Documents\Проект по умолчанию`, это **не git-репозиторий**,
  история изменений нигде не сохраняется — правки нужно описывать здесь.
- Готовые моды: `0_Core`, `Faction_Consortium`, `Faction_FreeCommunes`,
  `Faction_VenusProject`, `Faction_IceNeedles`.
- Все пять уже скопированы в `RimWorld\Mods`. **После правок в рабочей папке их нужно
  копировать в `Mods` заново**, иначе игра видит старую версию. Проверка:
  сравнить `Get-FileHash` одинаковых файлов в рабочей папке и в `Mods`.

## Package ID

| Мод | packageId |
|---|---|
| Core | `vlad.factionsofideologies.core` |
| Консорциум | `vlad.factionsofideologies.consortium` |
| Вольные Коммуны | `vlad.factionsofideologies.freecommunes` |
| Проект Венера | `vlad.factionsofideologies.venusproject` |
| Ледниглы | `vlad.factionsofideologies.iceneedles` |

Следующим фракциям давать `vlad.factionsofideologies.<короткое_имя>`.
Каждый мод фракции обязан зависеть от Core (`modDependencies` + `loadAfter`).

## Соглашения по Def'ам

- База фракции — ванильный `OutlanderFactionBase` (abstract, но `ParentName` работает).
  Для племенных фракций можно смотреть `TribeBase`, но у нас пока все «аутлендеры».
- Всё, что берётся из DLC, оборачивать в `MayRequire="Ludeon.RimWorld.X"` —
  и def'ы, и элементы списков, и даже `<li>` в `weaponTags`/`apparelRequired`.
  Комбинация DLC: `MayRequire="Ludeon.RimWorld.Biotech,Ludeon.RimWorld.Odyssey"`
  (нужны **оба**).
- Целый Def из DLC можно пометить `MayRequire` на самом элементе (`<PawnKindDef ... MayRequire="...">`):
  ванильная Odyssey так делает с `XenotypeDef`. Ссылки на такой Def в списках
  (`pawnGroupMakers/options`) тоже должны иметь `MayRequire`, иначе без DLC
  получится missing def. Так сделаны DLC-варианты пешек Проекта Венера.
- `requiredMemes` + `allowedMemes` (одинаковый список) фиксируют мемы без случайных добавок.
  Структура задаётся через `structureMemeWeights`.
- Одежда: не ставить в `apparelRequired` вещи с `<gender>Male/Female</gender>`
  (`Apparel_VestRoyal`, `Apparel_HatTop`, `Apparel_Corset`). Не комбинировать два предмета
  одного слоя (`Apparel_Parka` и `Apparel_Duster` — оба Shell; `Apparel_Tuque` и
  `Apparel_SimpleHelmet` — оба Overhead).
- В 1.6 `Apparel_ArmorRecon`, `Apparel_PowerArmor`, `Apparel_FlakVest`, `Apparel_Parka`,
  `Apparel_Tuque`, `Apparel_Duster` — **Core**, а `Apparel_ShirtRuffle` — Royalty.
- Оружие — только ванильные теги. Тег `BoltAction` не ванильный: его добавляет
  `Faction_IceNeedles/Patches/BoltActionTag.xml` через `PatchOperationConditional`
  (у `Gun_BoltActionRifle` вообще нет узла `weaponTags`).
- Лидер: `factionLeader=true` на одном из PawnKind'ов, который есть в группе `Settlement`.
  `fixedLeaderKinds` не обязателен. Титул — `leaderTitle`.
- Локализация: только RU в `Languages/Russian/DefInjected/<DefType>/`.
  Английские подписи — прямо в Def'ах. Для описаний в переводах нужны литеральные `\n\n`.
- Иконки и `settlementTexturePath` пока ванильные; свои — Этап 4.

## Как форсируются прецепты (важный нюанс)

`FactionDef` не умеет задавать список прецептов напрямую. Две использованные схемы:

**Ледниглы:**
1. Патч `Patches/IdeoPrecepts.xml` добавляет мем `Loyalist` в `associatedMemes`
   прецептов `DrugUse_Prohibited` и `Charity_Important`.
2. В `FactionDef.disallowedPrecepts` перечислены все конкурирующие прецепты
   для вопросов DrugUse/Slavery/Charity.

**Вольные Коммуны:**
1. Патч добавляет `Individualist` в `associatedMemes` прецептов
   `DrugUse_MedicalOrSocial`, `Charity_Worthwhile`, `AutonomousWeapons_Disapproved`.
2. Отдельная операция удаляет `Raider` из `conflictingMemes` у `Slavery_Abhorrent` —
   иначе мем Raiders делает прецепт недоступным.
3. `disallowedPrecepts` запрещает конкурентов по DrugUse/Slavery/Execution/Charity/
   AutonomousWeapons.
4. Мем `Raider` сам требует один прецепт рейдов и один прецепт казни. Поэтому
   `Execution_Abhorrent` недостижим: оставлен только `Execution_HorribleIfInnocent`
   из списка `requireOne`.

**Проект Венера:**
1. Патч добавляет `Proselytizer` в `associatedMemes` прецептов
   `Charity_Essential` и `Slavery_Abhorrent`, а `Transhumanist` — в
   `OrganUse_HorribleNoSell` и `DrugUse_Prohibited`.
2. `TreeCutting_Disapproved` и `AutonomousWeapons_Disapproved` уже привязаны
   к `NaturePrimacy`; `MeatEating_Disapproved` доступен всем мемам.
3. `disallowedPrecepts` запрещает конкурентов по Charity/Slavery/OrganUse/
   DrugUse/TreeCutting/MeatEating/AutonomousWeapons, а также казни,
   каннибализм, рейдерство и все `Research`, кроме `Research_VeryFast`.

**Побочный эффект:** патчи меняют ванильные PreceptDef'ы глобально, поэтому
игрок с теми же мемами тоже сможет выбирать эти прецепты. Если нужна строгая
изоляция по фракциям — переносить логику в C# (генерация идеологии фракции).

## C# и сборка

- SDK: `dotnet` 10/11, сборка идёт офлайн (ref-паки net472 уже в кэше NuGet).
- Пример проекта: `Faction_IceNeedles/Source/IceNeedles.csproj`.
- Ссылки на игру:
  - `RimWorld\RimWorldWin64_Data\Managed\Assembly-CSharp.dll`
  - `RimWorld\RimWorldWin64_Data\Managed\UnityEngine.CoreModule.dll`
  - `RimWorld\Mods\Harmony\1.6\Assemblies\0Harmony.dll`
- Сборка: `cd Faction_IceNeedles\Source; dotnet build -c Release`.
  DLL кладётся в `Faction_IceNeedles/Assemblies/` (задано в csproj).
- C#-мод обязан объявить зависимость `brrainz.harmony` и `loadAfter` на неё.
- Патч Ледниглов: `TileFinder.RandomSettlementTileFor` с сигнатурой
  `(PlanetLayer, Faction, bool, Predicate<PlanetTile>)`. Трёхпараметрическая
  перегрузка вызывает четырёхпараметрическую, поэтому патча одной достаточно.
  Prefix оборачивает `extraValidator` и разрешает только `IceSheet`, `SeaIce`,
  `Tundra`, `GlacialPlain`.
- Если обновится версия игры и сигнатура изменится: не гадать, а прочитать метаданные
  `Assembly-CSharp.dll` через `System.Reflection.Metadata` (так и была найдена
  сигнатура) или посмотреть исходники похожих модов в Workshop.
- Для этого в `Tools/RwMeta` лежит готовый консольный проект (не мод, в игру не копируется):
  `cd Tools\RwMeta; dotnet run -- "C:\...\RimWorld\RimWorldWin64_Data\Managed\Assembly-CSharp.dll"`.
  Сейчас он печатает сигнатуры `TileFinder.RandomSettlementTileFor`; чтобы посмотреть
  другое — поправить фильтр по имени типа/метода в `Program.cs`. Читает только метаданные,
  игру не запускает. `Assembly.LoadFrom` для этой задачи не использовать — падает
  со `StackOverflowException`.
- Изменения в мире (генерация поселений) применяются только к **новому миру**;
  в старых сохранениях поселения не переезжают.

## `minSettlementTemperatureChanceCurve`

Поле принимает `GenTemperature.MinTemperatureAtTile(tile)` (минимальная температура
тайла) и умножает вес тайла. 0 отсекает тайл. У Ледниглов это фолбэк на случай,
если Harmony-патч не загрузился.

## Отношения между фракциями (Этап 3)

- `0_Core/Data/RelationsMatrix.xml` — **не Defs**, игра его не читает.
- Формат: `<Relation a="Faction_X" b="Faction_Y" goodwill="-100..100" />`.
- Будущий C#-компонент должен пропускать пары, где хотя бы одной фракции нет в игре,
  и применять goodwill через `SetRelationDirect`.
- Матрица уже содержит пары для Консорциума, Вольных Коммун, Проекта Венера
  и Ледниглов.

## defName всех 17 фракций из DESIGN.md

`Faction_STR`, `Faction_FreeCommunes`, `Faction_Consortium`, `Faction_NorthernDirectorate`,
`Faction_BurnedStates`, `Faction_DigitalMandate`, `Faction_SandsCaliphate`,
`Faction_EconomicForum`, `Faction_VenusProject`, `Faction_IronOrder`,
`Faction_MolePeople`, `Faction_Skyfolk`, `Faction_JewishCommunity`, `Faction_AtomSkull`,
`Faction_Patricracy`, `Faction_Cartel`, `Faction_IceNeedles`.

## Чек-лист новой фракции

1. Скопировать структуру мода, задать новый packageId и зависимость от Core.
2. `FactionDef`: tech, цвет, мемы, культура, торговцы, `pawnGroupMakers`
   (`Combat`, `Peaceful`, `Trader`, `Settlement`, `Settlement_RangedOnly`).
3. PawnKind'ы: `apparelRequired` без конфликтов слоёв и без gender-locked вещей,
   `weaponTags` только ванильные, лидер — `factionLeader=true`.
4. RU-локализация в `DefInjected` (label/labelPlural/description).
5. Добавить отношения в `0_Core/Data/RelationsMatrix.xml` (не забыть пары
   с уже существующими фракциями).
6. Если нужна фишка с worldgen/инцидентами — отдельный `Source` + сборка в `Assemblies`
   и зависимость от Harmony.
7. Обновить этот README и скопировать мод в `RimWorld\Mods`.

## Быстрая проверка перед запуском

- Well-formedness: распарсить все `*.xml` через `[xml]` в PowerShell.
- Ссылки: сверить defName одежды/оружия/торговцев/мемов/ксенотипов с ванильными
  `Data`/`Mods` (в прошлый раз для этого использовался ad-hoc PowerShell-скрипт,
  он не сохранён — при необходимости собрать заново).
- Console PowerShell может показывать русский текст как `����` — это кодировка вывода,
  сами файлы в UTF-8; проверять через `Get-Content -Encoding utf8`.

