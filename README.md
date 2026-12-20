# Factions of Ideologies

Моды фракций для RimWorld 1.6.4871. Сейчас готовы общий каркас, **Консорциум** (монополисты), **Вольные Коммуны** (анархисты), **Проект Венера** (утопия ресурсной экономики), **Выжженные Штаты** (постъядерные США) и **Ледниглы** (полярные охотники). Отдельно лежит собственный 3D-просмотр карты **3dCamRim+** (папка `Voxel3D`, без сторонних 3D-модов, только Harmony).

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

Faction_BurnedStates/    — мод фракции «Выжженные Штаты»
  About/About.xml
  Defs/
    FactionDefs/Faction_BurnedStates.xml    — фракция + лут рейдов
    PawnKindDefs/PawnKinds_BurnedStates.xml — 7 базовых типов + 2 DLC-варианта
    RulePackDefs/Namers_BurnedStates.xml    — имена штатов, убежищ и руин
  Patches/
    IdeoPrecepts.xml                        — прецепты для мемов Individualist/Loyalist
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

Voxel3D/                 — мод собственного 3D-просмотра карты 3dCamRim+ (M1: база)
  About/About.xml
  Assemblies/Voxel3D.dll                — Harmony-патчи + 3D-хост (сборка из Source)
  Source/                                — исходники (не обязателен для игры)
  Languages/Russian/Keyed/Voxel3D.xml    — подсказка по управлению
  Languages/English/Keyed/Voxel3D.xml

Tools/RwMeta/            — утилита чтения метаданных Assembly-CSharp.dll (не мод)
  Program.cs             — rwmeta <dll> <тип> [regex] [--enum] [--il]
  rwmeta.csproj
```

## Установка

1. Скопируйте нужные папки (`0_Core` и моды фракций) в
   `...\Steam\steamapps\common\RimWorld\Mods\`.
2. Включите в списке модов сначала **Factions of Ideologies: Core**, затем
   нужные фракции (**Консорциум**, **Вольные Коммуны**, **Проект Венера**,
   **Выжженные Штаты**, **Ледниглы**). Для Ледниглов также нужен **Harmony**
   (объявлен зависимостью).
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

## Что реализовано у Выжженных Штатов

- `FactionDef` на базе `OutlanderFactionBase`: Industrial, выцветший синий
  `(0.30, 0.40, 0.55)`, до 1 фракции в мире, **без осад** — только небольшие
  налёты мародёров. Оборона поселений работает.
- Идеология: `Individualist + Loyalist`, структура `Structure_Ideological`.
  `requiredMemes` и `allowedMemes` зафиксированы; лишние и враждебные мемы
  (`Collectivist`, `FleshPurity`, `HighLife`, `Raider`, `Supremacist`,
  `PainIsVirtue`, `Nudism`, `Blindsight`) запрещены в `disallowedMemes`.
- Прецепты DESIGN.md: `Charity_Important`, `Slavery_Abhorrent`,
  `Cannibalism_Abhorrent`, `DrugUse_MedicalOrSocial`.
  `Patches/IdeoPrecepts.xml` добавляет `Individualist` в `Charity_Important`
  и `DrugUse_MedicalOrSocial`; `Slavery_Abhorrent` уже привязан к
  `Individualist`, а `Cannibalism_Abhorrent` — прецепт по умолчанию
  (без `associatedMemes`). Конкуренты запрещены в
  `FactionDef.disallowedPrecepts`.
- Ксенотипы (Biotech): 45% `Waster` («пустошник»); без Biotech — базовые люди.
- Пешки: шериф (лидер), мародёр, стрелок, снайпер, сапёр, охранник убежища,
  торговец. DLC-варианты: радиационный сапёр в противогазе (Biotech)
  и учёный убежища в лабораторном халате (Anomaly).
- Снаряжение — только ванильные ThingDef'ы: футболка, штаны, куртка **или**
  плащ, бронежилет, простой шлем, тканевая маска, ковбойская шляпа,
  противогаз (Biotech), лабораторный халат (Anomaly). В одном наборе не больше
  одной вещи на слой Overhead и одной на Shell.
- Оружие — ванильные теги: `SimpleGun`, `ShortShots`, `SniperRifle`,
  `AssaultRifle`, `GunHeavy`, `GrenadeDestructive`, `NeolithicMeleeBasic`.
- Торговля: bulk goods, exotic, combat supplier и орбитальные караваны;
  довоенный лут, компоненты, медикаменты, скрап; покупают еду и топливо.
- Генераторы имён штатов/союзов и убежищ/руин.
- Русская локализация фракции и пешек.
- Лут налётов: скрап, компоненты, медицина, топливо, бронежилеты, плащи,
  помповое ружьё и магазинная винтовка.
- Отношения добавлены в `0_Core/Data/RelationsMatrix.xml`: +Европа,
  +Монополисты, +Венера, +Община; −Россия, −Китай, −Анархисты, −Атомный Череп;
  0 Коммунисты, 0 Халифат. Заодно устранена старая противоречивая пара
  `BurnedStates ↔ STR` (−40 против 0): по DESIGN.md США и коммунисты
  нейтральны, оставлен 0.

**Ограничение стартовых отношений:** как и у остальных фракций, в `FactionDef`
нет `startingGoodwill` — пары из `RelationsMatrix.xml` применит C#-компонент
Этапа 3. До него фракция стартует нейтрально.

**DLC-варианты пешек:** целые `PawnKindDef` помечены `MayRequire` на элементе,
а ссылки в `pawnGroupMakers` — `MayRequire` на `<li>` (как у Проекта Венера).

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

## Что реализовано в 3dCamRim+ (бывший Voxel 3D, M1 — база)

Собственный 3D-просмотр текущей карты RimWorld, без RimVision и других 3D-модов;
единственная зависимость — **Harmony** (`brrainz.harmony`). Мод ничего не меняет
в Def'ах и симуляции: он только читает `Map` и рисует снимок своей камерой.

- **Вход/выход:** `F9` — открыть 3D-сцену (только в игре, на карте), `F9` или `Esc` —
  вернуться. На время просмотра ванильные `Root.Update`, `Root_Play.Update`
  (то есть `Game.UpdatePlay` → `TickManager.TickManagerUpdate`), `Root.OnGUI` и
  `CameraDriver.Update` не выполняются — игра полностью замирает, а после выхода
  продолжает идти с той же скоростью, что была до входа. `TickManager` при этом не
  трогаем (сеттер `CurTimeSpeed` имеет приватную проверку `PlayerCanControl` и может
  показать ванильное сообщение). В кадре выхода ванильный ввод тоже не пускается,
  чтобы `Esc` не открыл меню паузы.
- **Камера:** свободный полёт `WASD`/стрелки, вверх/вниз `Space`/`E` и `Ctrl`/`Q`,
  обзор — зажать ПКМ и вести мышью (курсор не блокируется), скорость — колесо мыши,
  ускорение — `Shift`.
- **Рендер:** своя `UnityEngine.Camera` на слое 31 рендерит сцену в `RenderTexture`
  размером с экран; хост (`MonoBehaviour` с `DontDestroyOnLoad`) выводит его через
  `GUI.DrawTexture` в `OnGUI` и рисует подсказку. Сцена стоит далеко от карты
  (смещение 50000), чтобы не пересекаться с ванильными камерами.
- **Геометрия снимка** (строится заново при каждом входе):
  - земля — квады 1×1 по клеткам с текстурами террейна (`TerrainGrid.TerrainAt` +
    `GetMaterial`), разбитые на чанки 24×24 и сгруппированные по материалу;
  - постройки — коробки по размеру `RotatedSize`; стены (`BuildingProperties.isWall`),
    природная скала (`isNaturalRock` — у `RockBase` в XML нет `isWall`, поэтому раньше
    гора получалась высотой 1 блок) и двери (`Building_Door`) — высотой **3 блока**,
    грань режется на 3 текстуры по вертикали; заборы/провода/крепления — 0.7,
    сиденья — 0.55, остальное — 1.0. В 0.1.6 учитывается `mainTextureScale` /
    `mainTextureOffset` материала (атласы стен 4×4): для стен из ванильного атласа
    берётся изолированный тайл, его верхняя площадка идёт на крышу блока, а светлая
    боковая полоса — на вертикальные грани (по одному повтору на блок высоты);
    у остальных построек в 0.1.7 они больше не рисуются кубами с текстурой на всех
    гранях: мебель, верстаки, заборы и прочие не-стены строятся тем же однослойным
    плоским объёмом, что и лежачие предметы (верх с оригинальной текстурой на высоте
    ~0.4–0.6 блока и чёрные стенки по контуру альфы), с учётом `drawSize`,
    поворота постройки и тайла атласа (альфа вырезается по `uvRect`);
  - растения делятся на 3 класса: **трава** (низкая, ~0.25–0.45 блока), **кусты**
    (средние, ~0.6–1.1 блока) и **деревья** (крупные, 2.4–3.0 блока, взрослое — ровно
    3 блока вверх); рост растения влияет на размер в пределах класса. Растения
    **плоские**: две скрещённые плоскости с оригинальной cutout-текстурой и
    отдельным **чёрным контуром по внешнему силуэту** (0.1.6): маска `alpha ≥ 128`,
    сглаживание, заливка внутренних дырок, увеличенное разрешение (до 512 px),
    мягкий альфа-край, рисуется прозрачным материалом чуть позади спрайта;
    внутренних чёрных линий и объёма у стоящих растений нет;
  - предметы, обломки (в т.ч. камни), ресурсы и трупы — **лежат** и получают
    **однослойный объём**: сверху оригинальная текстура с cutout-альфой, по
    контуру силуэта — вертикальные **чёрные стенки**, высота постоянная по всей
    площади и своя для каждого вида предмета. В 0.1.6 контур строится через
    marching squares по билинейной альфе (гладкая линия без ступеней и рваных краёв),
    разрешение маски поднято до 192 (трупы/обломки) и 128 (прочие предметы);
    высота: обломки ~0.65 блока, трупы ~0.30, обычные предметы 0.06–0.26 в
    зависимости от массы (еда/лекарства/одежда/оружие ограничены 0.08–0.11);
  - пешки (0.1.6): человекоподобные — билборд с портретом из `PortraitsCache.Get`,
    скопированным в собственную `Texture2D` (кэш `PortraitsCache` переиспользует
    `RenderTexture`, поэтому хранить его напрямую нельзя), высота `1.9 × BodySize`;
    животные — плоский билборд по южной графике пешки (`Graphic`/`MatSouth`) в
    масштабе `drawSize`; билборды поворачиваются к камере по рысканью;
  - предметы с битой текстурой (`BaseContent.BadTex` / `BadMat`, «BadTexture») в
    сцену не попадают (0.1.6), их число пишется в лог.
- **Материалы:** `ShaderDatabase.Cutout` для непрозрачного и `ShaderDatabase.Transparent`
  для портретов; затенение запечено в цвета вершин (верх светлее, бока темнее),
  яркость умножается на текущую освещённость неба (`SkyManager.CurSkyGlow`), цвет неба
  тоже меняется от дня к ночи. Материалы и меши кэшируются и уничтожаются при выходе.
- **Что пока не сделано (следующие надстройки):** соединённые стены (единый блок
  длиной в несколько клеток и без внутренних граней), крыши и этажи выше нуля,
  динамическое освещение/тени, обобщённая экструзия спрайтов для нестандартных
  построек, вид от первого лица, обновление сцены без перезахода.

**Ограничения M1:** снимок статичный (построен на момент входа; изменения карты
видны после выхода и повторного `F9`), пешки не анимируются, поворот камеры —
только рысканье/тангаж. Проверка в игре — вручную (см. ниже).

## Что дальше (по DESIGN.md)

- **Этап 3:** C# `FactionRelationsWorldComponent` в `0_Core`, который читает
  `Data/RelationsMatrix.xml` и применяет отношения между установленными фракциями.
- **Этап 3:** уникальные инциденты Ледниглов.
- **Этап 4:** иконки фракций 128×128 вместо ванильных и портреты лидеров.
- Остальные фракции — по тем же лекалам (следующая по порядку DESIGN.md — Мандат Алгоритма).

## Проверка

Все XML прошли проверку на well-formedness. Имена полей `FactionDef` / `PawnKindDef` /
`IdeoPresetDef` сверены с ванильными Defs 1.6.4871; все ссылки на одежду, оружие,
торговцев, мемы, стили, культуры и ксенотипы существуют в Core или официальных DLC.
Для Проекта Венера отдельно проверены слои элтекс-комплекта (OnSkin + Middle + Shell),
силовой брони (Middle + Shell), вакуумного скафандра (Middle + Shell + Overhead)
и аксессуаров (Belt). У Выжженных Штатов проверены слои базового комплекта
(OnSkin + Middle + Shell + Overhead), отсутствие двух вещей на один слой
и DLC-источники противогаза (Biotech) и лабораторного халата (Anomaly).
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
  `Faction_VenusProject`, `Faction_BurnedStates`, `Faction_IceNeedles`, `Faction_Kenoses`, `Voxel3D`.
- Все восемь уже скопированы в `RimWorld\Mods`. **После правок в рабочей папке их нужно
  копировать в `Mods` заново**, иначе игра видит старую версию. Проверка:
  сравнить `Get-FileHash` одинаковых файлов в рабочей папке и в `Mods`.
  Для `Voxel3D` в `Mods` не копировать `Source/obj` (мусор сборки).

## Package ID

| Мод | packageId |
|---|---|
| Core | `vlad.factionsofideologies.core` |
| Консорциум | `vlad.factionsofideologies.consortium` |
| Вольные Коммуны | `vlad.factionsofideologies.freecommunes` |
| Проект Венера | `vlad.factionsofideologies.venusproject` |
| Выжженные Штаты | `vlad.factionsofideologies.burnedstates` |
| Ледниглы | `vlad.factionsofideologies.iceneedles` |
| Кенозисы | `vlad.factionsofideologies.kenoses` |
| 3dCamRim+ | `vlad.voxel3d` |

Следующим фракциям давать `vlad.factionsofideologies.<короткое_имя>`.
Каждый мод фракции обязан зависеть от Core (`modDependencies` + `loadAfter`).
`Voxel3D` — отдельный мод, зависит только от Harmony.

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

**Выжженные Штаты:**
1. Патч добавляет `Individualist` в `associatedMemes` прецептов
   `Charity_Important` и `DrugUse_MedicalOrSocial`.
2. `Slavery_Abhorrent` уже привязан к `Individualist`, а `Cannibalism_Abhorrent`
   доступен как прецепт по умолчанию (без `associatedMemes`).
3. `disallowedPrecepts` запрещает конкурентов по Charity/Slavery/Cannibalism/
   DrugUse.

**Побочный эффект:** патчи меняют ванильные PreceptDef'ы глобально, поэтому
игрок с теми же мемами тоже сможет выбирать эти прецепты. Если нужна строгая
изоляция по фракциям — переносить логику в C# (генерация идеологии фракции).

## C# и сборка

- SDK: `dotnet` 10/11, сборка идёт офлайн (ref-паки net472 уже в кэше NuGet).
- Примеры проектов: `Faction_IceNeedles/Source/IceNeedles.csproj`,
  `Voxel3D/Source/Voxel3D.csproj`.
- Ссылки на игру:
  - `RimWorld\RimWorldWin64_Data\Managed\Assembly-CSharp.dll`
  - `RimWorld\RimWorldWin64_Data\Managed\UnityEngine.CoreModule.dll`
  - `RimWorld\Mods\Harmony\1.6\Assemblies\0Harmony.dll`
  - для `Voxel3D` дополнительно модули Unity из `Managed\`: `IMGUIModule`,
    `InputLegacyModule`, `TextRenderingModule` (все с `Private=false`).
- Сборка: `cd Faction_IceNeedles\Source; dotnet build -c Release` (или
  `cd Voxel3D\Source; dotnet build -c Release`). DLL кладётся в `Assemblies/`
  рядом с папкой `Source` (задано в csproj).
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
  `dotnet Tools\RwMeta\bin\Release\net10.0\rwmeta.dll <Assembly-CSharp.dll> <ПолноеИмяТипа> [regex]`
  печатает поля/свойства/методы типа; `--enum` — значения enum; `--il` с именем метода
  (`... rwmeta.dll <dll> Verse.Root_Play Update --il`) — строки и вызовы из IL метода.
  Читает только метаданные, игру не запускает. `Assembly.LoadFrom` для этой задачи
  не использовать — падает со `StackOverflowException`.
- Изменения в мире (генерация поселений) применяются только к **новому миру**;
  в старых сохранениях поселения не переезжают.

## `minSettlementTemperatureChanceCurve`

Поле принимает `GenTemperature.MinTemperatureAtTile(tile)` (минимальная температура
тайла) и умножает вес тайла. 0 отсекает тайл. У Ледниглов это фолбэк на случай,
если Harmony-патч не загрузился.

## Voxel3D (3dCamRim+): заметки по реализации

- Точка входа — `Voxel3DBootstrap` (`[StaticConstructorOnStartup]`): вешает
  Harmony-патчи (`new Harmony("vlad.voxel3d").PatchAll()`) и создаёт
  `DontDestroyOnLoad`-объект `Voxel3D_Host` с компонентом `Voxel3DHost`.
- **Важно про патчи:** `Verse.Root_Play.Update` переопределяет `Root.Update` и
  **после** `base.Update()` вызывает `Game.UpdatePlay` (там симуляция и ввод).
  Поэтому блокировать нужно и `Root.Update`, и `Root_Play.Update`, а не только
  базовый `Root.Update`. `Root.OnGUI` в 1.6 не переопределён — его патча достаточно,
  чтобы убрать ванильный UI и `CameraDriverOnGUI`/`WorldCameraDriverOnGUI`.
  `CameraDriver.Update` патчится отдельно. Все патчи — Prefix, возвращающий
  `!Voxel3DHost.BlocksVanillaUpdate` (активен 3D **или** ещё идёт кадр выхода
  `Time.frameCount <= SuppressUntilFrame`, чтобы `Esc`/`F9` не сработали в игре
  повторно в том же кадре).
- `TickManager` — обычный класс (не MonoBehaviour), его `TickManagerUpdate` вызывается
  только из `Game.UpdatePlay` (проверено по IL), поэтому блокировки `Root_Play.Update`
  достаточно: скорость игры и `TimeSpeed` не меняются, после выхода игра продолжает
  идти как шла. `TickManager.CurTimeSpeed` не трогаем: его сеттер вызывает приватный
  `get_PlayerCanControl()` и при отказе показывает ванильное сообщение через
  `Messages.Message`.
- `Voxel3DHost` живёт в `Update`/`OnGUI`. В `OnGUI` рисует `RenderTexture` через
  `GUI.DrawTexture(..., ScaleMode.StretchToFill, false)` и подсказку. `GUI.depth = -1000`.
  RT создаётся под `Screen.width/height` (ARGB32, depth 24) и пересоздаётся при смене
  разрешения; камера привязывается к RT в `EnsureRT` **до** раннего выхода (RT
  переживает выход из 3D, а камера создаётся заново при каждом входе — иначе на
  втором входе камера осталась бы без `targetTexture`).
- Мир 2D, поэтому 3D — чисто визуальный снимок: `Voxel3DScene.Build(map, root, ambient)`
  читает `map.terrainGrid`, `map.listerThings.AllThings`, `map.mapPawns.AllPawnsSpawned`.
  Сцена кладётся в `GameObject` со смещением `(50000, 0, 50000)`, все объекты —
  на слое 31; камера имеет `cullingMask = 1 << 31`, `nearClipPlane=0.1`,
  `farClipPlane=2000`, `fieldOfView=55`, `allowHDR=false`, `allowMSAA=false`.
- Материалы: `ShaderDatabase.Cutout` (непрозрачные) и `ShaderDatabase.Transparent`
  (портреты пешек). В 1.6 это шейдеры `Map/Cutout` и `Map/Transparent` (см.
  `ShaderDatabase..cctor`). Они unlit и используют цвет вершин (как меши секций карты),
  поэтому затенение запечено в `MeshBuilder`: верх `1.0`, восток `0.88`, юг `0.92`,
  север `0.74`, запад `0.66`. Цвет материала/вершин дополнительно умножается на
  `ambient` от `SkyManager.CurSkyGlow`; фон камеры — смесь ночного и дневного неба.
  Материалы кэшируются по `(instanceID текстуры, квантованный Color32, transparent)`;
  при `Dispose` уничтожаются материалы, меши и билборды.
- Геометрия: `MeshBuilder` (вершины/нормали/UV/цвета/треугольники, `IndexFormat.UInt32`
  при >65000 вершин). Земля — `AddTopQuad` (Y=0) по клеткам, чанки 24×24, группировка
  по материалу; `TerrainGrid.GetMaterial(terrain, false, colorDef)` даёт текстуру и цвет.
  Постройки — `AddBox(x0..x1, z0..z1, y0..y1, verticalTiles)` по `RotatedSize`:
  `isWall` **или `isNaturalRock`** и `Building_Door` → высота 3 и 3 текстурных блока
  по вертикали; `isFence`/`isPowerConduit`/`isAttachment` → 0.7; `isSittable` → 0.55;
  иначе 1.0. Природная скала (`RockBase` в `Data/Core/Defs/ThingDefs_Buildings/
  Buildings_Natural.xml`) задаёт только `<isNaturalRock>true</isNaturalRock>` без
  `<isWall>`, а `MineableSteel`/`CollapsedRocks` и прочие `RockBase` наследуют его
  (у `CollapsedRocks` `isNaturalRock=false`).
  Текстура берётся из `Graphic.MatAt(rot, thing)` → `MatSingle`, цвет — `mat.color *
  thing.DrawColor`. `ThingCategory.Corpse` в 1.6 **не существует** (трупы — тоже
  `ThingCategory.Item`, выделяются проверкой `t is Corpse`).
  **Объёмные спрайты (0.1.5):** новый файл `Voxel3DSpriteVolume.cs` —
  `SpriteVolumeCache` читает альфу текстуры (`Texture2D.GetPixels32()`, а для
  нечитаемых текстур из `resources.assets` — GPU-блит `Graphics.Blit` во временный
  `RenderTexture` + `ReadPixels`), кэширует её по `GetInstanceID()`, находит
  непрозрачный силуэт (bbox пикселей с alpha ≥ 128) и режет **только его** на сетку
  `gw×gh` (ячейка непрозрачна, если доля пикселей с alpha ≥ 128 ≥ 0.25; UV остаются
  в координатах всей текстуры, геометрия занимает место силуэта внутри `drawSize`):
  - **стоящие (растения):** никакого объёма. `GetOutlineTexture(tex, radius)` строит
    отдельную текстуру-кольцо: пиксель чёрный, если он прозрачен, но в радиусе
    `radius` (1 для травы, 2 для кустов/деревьев) есть непрозрачный пиксель. Кольцо
    рисуется на том же кваде чуть позади спрайта, поэтому даёт ровный чёрный контур
    по вырезке и не закрашивает внутренние прозрачные дырки. Сами растения — две
    скрещённые плоскости, каждая с двух сторон (`±0.0005`), масштабы 0.45/1.1/3.0;
  - **лежащие (предметы/обломки/трупы):** один слой. Верх — квад с полной текстурой
    на `y=1` (масштаб по Y задаёт высоту), стенки — чёрные квады строго по границам
    непрозрачной маски от `y=0` до `y=1`; горизонтальные и вертикальные границы
    сливаются в пробеги, поэтому ровный край — один квад, а не лесенка из клеток.
    Стенка смотрит в прозрачную сторону. Разрешение маски: 96 для обломков и трупов,
    64 для прочих предметов; `Hmax`: обломки 0.65, трупы 0.30, обычные предметы
    `0.06 + 0.20*sqrt(clamp(BaseMass/2))` (еда/лекарства ≤ 0.08, одежда/оружие
    ≤ 0.11), `y = 0.02 + (thingIDNumber & 7) * 0.002`. Меши `Plants`, `PlantOutlines`
    и `Lying`.
  Шаблоны мешей кэшируются в `SpriteVolumeCache` по `(instanceID текстуры, R)`;
  кольца — по `(instanceID текстуры, radius)`. На каждое растение/предмет —
  `MeshBuilder.AppendTemplate(tpl, offset, scale)` (без пересчёта сетки). Если
  текстуру не удалось прочитать — фолбэк на `AddCross` / `AddFlatQuad`. В лог
  пишется «коробок / растений с обводкой / объёмных лежачих предметов / пешек
  (фолбэк)». Боковины чёрные при любой освещённости, т.к. цвет вершин умножается
  на цвет материала.
- **Растения (0.1.2):** `ClassifyPlant` делит по данным Def'а (работает для модовых):
  - `Tree`: `PlantProperties.IsTree` (в IL: `harvestTag == "Wood"`, также
    `forceIsTree`/`treeCategory`) или `treeCategory != TreeCategory.None`
    (`TreeCategory`: `None/Mini/Full/Super`). Размер: `TreeHeight = 3.0`,
    `TreeWidth = 2.0`, масштаб `Lerp(0.8..1, Growth)` → 2.4–3.0 в высоту;
  - `Bush`: не дерево, но `visualSizeRange.max >= 0.95` (у `Plant_Bush` 0.7~1.1,
    `Plant_Agave` 0.9~1.4, `Plant_Berry` 0.95~1.7, кукуруза 0.5~1.4) или
    `Graphic.drawSize.x >= 1.4` (`Plant_Brambles`: range 0.7~0.85, но drawSize 1.7).
    Размер: `BushHeight = 1.1`, `BushWidth = 1.15`, масштаб `Lerp(0.55..1, Growth)`;
  - `Grass`: остальное (обычная трава 0.4~0.6, высокая трава 0.7~0.85, одуванчик
    0.3~0.4 и т.п.). Размер: `GrassHeight = 0.45`, `GrassWidth = 0.65`, масштаб
    `Lerp(0.55..1, Growth)`. `FloatRange` — struct с полями `min`/`max`.
  - Значения `visualSizeRange`/`drawSize`/`harvestTag`/`treeCategory` сверены с
    ванильными `Data/Core/Defs/ThingDefs_Plants/*.xml` (например, у всех деревьев
    `harvestTag=Wood` и `treeCategory=Full`, у какао `forceIsTree=true`).
- Пешки: `PortraitsCache.Get(p, 256×256, Rot4.South, Vector3.zero, 1f, true, false,
  true, true, null, null, false, null)` возвращает `RenderTexture` (13 аргументов,
  проверено по метаданным); на ошибку — до 3 предупреждений в лог, дальше фолбэк на
  `MatAt` пешки. Билборд — отдельный `Mesh` (1.35×1.35, низ в `y=0.03`), поворачивается
  к камере по рысканью (`Quaternion.Euler(0, yaw, 0)`). Пока 3D активно,
  `Root.Update` не вызывается, поэтому `PortraitsCacheUpdate` не крутится и RT портретов
  не перерабатываются.
- Управление в `Voxel3DHost.UpdateActive`: `WASD`/стрелки — горизонтальный полёт,
  `Space`/`E` вверх, `Ctrl`/`Q` вниз, `Shift` ×3 скорость, колесо — множитель скорости
  `1.2^(scroll*5)` от 2 до 120, `F9`/`Esc` — выход. Позиция камеры ограничена
  `[-2..size+2]` по X/Z и `[0.6..140]` по Y.
- **Мышь (исправлено в 0.1.1):** в `InputManager` RimWorld **нет осей `Mouse X`/`Mouse Y`**
  (в `RimWorldWin64_Data/globalgamemanagers` из стандартных осей есть только
  `Mouse ScrollWheel`), поэтому `Input.GetAxisRaw("Mouse X")` бросал исключение и обзор
  не работал. Теперь обзор считается по дельте `Input.mousePosition` между кадрами,
  пока зажата ПКМ (`LookSensitivity = 0.22` градуса на пиксель, наклон `pitch` в
  пределах `-20..85`). Курсор **не** блокируется: в `CursorLockMode.Locked`
  `Input.mousePosition` замирает в центре окна. На первом кадре нажатия ПКМ позиция
  запоминается без скачка. Колесо по-прежнему через `Input.GetAxisRaw("Mouse ScrollWheel")`.
- **Гора высотой 3 (исправлено в 0.1.1):** природная скала теперь идёт по ветке
  `isWall || isNaturalRock` → высота 3 и 3 текстурных блока по вертикали, как у стен.
- Снимок статичен: строится при входе; после изменений карты — выйти и нажать `F9`
  снова. Ошибки в 3D-режиме ловятся в `Update`: лог `[3dCamRim+] ...` и аварийный выход.
- **Исправления 0.1.6:** `TryGetLook` читает подобласть атласа из `mainTextureScale` /
  `mainTextureOffset` и передаёт UV-прямоугольник в `MeshBuilder` (`AddBox`/`AddTopQuad`/
  `AddFlatQuad`/`AddWallBox`, боковины стены — `AddSides` с повтором по высоте);
  `GetWallUv` режет изолированный тайл ванильного атласа 4×4 (`0.1875`, отступ
  `0.03125`) на верх (0.20..0.80 × 0.40..0.94) и бок (0.20..0.80 × 0.02..0.34);
  битые текстуры (`BaseContent.BadTex`/`BadMat`, `name == "BadTexture"`) пропускаются
  со счётчиком `BadTextureSkipped`; обводка растений — `BuildSilhouette` (маска,
  большинство, flood-fill дырок от края), апскейл до 512 px билинейно, дистанционное
  поле (чемфер 1/√2), мягкий край, материал `Transparent`; лежачие — `BuildLying`
  на marching squares с узлами в центрах пикселей bbox, стенки двусторонние,
  UV стенок — самый непрозрачный пиксель ячейки; в 0.1.7 `SpriteVolumeCache.GetLying`
  принимает `uvRect` и вырезает альфу/bbox из атласа (`AlphaTexture.SubRegion`),
  верх и стенки получают UV исходного тайла; `AppendTemplate` умеет поворот на
  90/180/270° по часовой (`quarterTurns`), поэтому не-стены-постройки ложатся
  плитой по `drawSize` и ориентации `t.Rotation`; пешки — копия портрета
  (`Graphics.Blit` → временный RT → `ReadPixels` в `Texture2D`), животные — билборд
  из `MatSouth` с `uvRect` и размером `drawSize`.
- **Исправление 0.1.8 (полосатые «шторки» под лежачими предметами):** UV стенок
  в `BuildLying` брались из пикселя ячейки сетки, а при разрешении 192 для мелких
  текстур (камни/обломки 28–64 px) многие ячейки контура попадали на
  полупрозрачные пиксели сглаживания (alpha < 128), и запасной UV указывал на
  угол bbox с alpha = 0. Cutout вырезал такие стенки, и от силуэта оставались
  отдельные вертикальные полосы. Теперь `AlphaTexture` хранит заведомо плотный
  пиксель (`solidX/solidY`, максимальная alpha), пиксель ячейки используется
  только при alpha ≥ 200, иначе берётся плотный пиксель — все сегменты стенок
  проходят cutout.
- **Версия 0.1.12:** большинство построек снова лежит как наземный спрайт;
  вертикальными остаются стены, двери, заборы и колонны. Колонны увеличены до
  трёх блоков и более. Солнце теперь плавно меняет направление, цвет и яркость,
  а облака медленно перемещаются.
- **Версия 0.1.11:** гейзеры переведены в лежачий наземный режим — отверстие
  больше не растягивается в вертикальную чёрную стену. Добавлено меню эффектов
  на **O**: переключатели солнца и облаков. Солнце использует направленный свет
  с мягкими тенями, облака пока являются тестовыми полупрозрачными объёмами.
- **Исправления 0.1.10:** заборы, батареи, урны и прочие не-стены теперь рисуются
  вертикальными направленными спрайтами вместо лежачих чёрных плит. Для
  `Graphic_Multi` используется материал текущего направления (`MatAt`), а высота
  вычисляется по пропорциям выбранной текстуры, поэтому картинка не растягивается
  по глубине постройки.
- **Исправления 0.1.9:** портрет пешки после копирования из RT переводится в
  двоичную альфу (`alpha ≥ 16 → 255`, иначе `0`) и рисуется материалом `Cutout`
  (альфа-тест вместо полупрозрачного смешивания) — пешки больше не просвечивают;
  заборы (`BuildingProperties.isFence`) снова стоят вертикальной коробкой высотой
  0.7 блока (`AddBox` с учётом `uvRect`), а не лежат плоской плитой; остальная
  мебель/верстаки остаются плоскими плитами.
- Что проверять в игре (вручную): мод виден в списке как **3dCamRim+** (`vlad.voxel3d`,
  зависит от Harmony); `F9` на карте открывает сцену, текстуры террейна и стен
  на месте, портреты/животные вменяемого размера, мышь/клавиши работают,
  `F9`/`Esc` возвращают игру с прежней скоростью; в `Player.log` нет ошибок
  `[3dCamRim+]`; повторный вход работает (камера снова получает RT). Если RT
  выводится вверх ногами или текстуры не видны — смотреть `Player.log`, это правится
  в `Voxel3DHost.OnGUI` / `Voxel3DScene.GetMaterial`.

## Отношения между фракциями (Этап 3)

- `0_Core/Data/RelationsMatrix.xml` — **не Defs**, игра его не читает.
- Формат: `<Relation a="Faction_X" b="Faction_Y" goodwill="-100..100" />`.
- Будущий C#-компонент должен пропускать пары, где хотя бы одной фракции нет в игре,
  и применять goodwill через `SetRelationDirect`.
- Матрица уже содержит пары для Консорциума, Вольных Коммун, Проекта Венера,
  Выжженных Штатов, Ледниглов и Кенозисов.

## Кенозисы (Faction_Kenoses)

- Зависимости: Core, `VanillaExpanded.VMemesE` (VIE — Memes and Structures),
  `Sarg.AlphaMemes`. Без VIE и Alpha Memes идеология не соберётся.
- Мемы: `forcedMemes` = `VME_Structure_Authoritarianism`, `VME_Gestalt`,
  `VME_HardcoreIndustrialism`, `AM_Monastic`. Мема «Christian» в установленных
  модах нет; `AM_Monastic` — ближайшая замена (аскетизм, `forcedTrait=Ascetic`
  через VEF). Если появится мод с христианским мемом — заменить здесь.
- Прецепты: `requiredPreceptsOnly=true` + `disallowedPrecepts` отсекают все
  альтернативы из `requireOne`. Итог: `VME_Mood_Shared`, `VME_DumbLabor_Exalted`,
  `DrugUse_Prohibited`. Ритуалов и ролей у идеологии нет.
- Культура `Kenotic` (`Defs/CultureDefs/Culture_Kenoses.xml`, RU — «кенотическая»):
  нужна для титула лидера. `LeaderTitleMaker_Kenotic` даёт `the Voice`
  (RU «единый голос»); `FactionDef.leaderTitle` — только fallback. В культуре
  включён `NamerIdeoKenotic` (RU-перевод строк — в `DefInjected/RulePackDef/Namers_Kenoses.xml`).
- Лидер: `KN_Voice` с `factionLeader=true`, продублирован в `fixedLeaderKinds`
  и с малым весом в `Settlement`; в рейды не попадает. Остальные пешки:
  `KN_Conscript`, `KN_Legionary`, `KN_Heavy` (пулемётчик, тег `KEN_LMG` через
  `Patches/KenosesLMGTag.xml` на `Gun_LMG`), `KN_Officer` и `KN_Voice` —
  элита со `SpacerGun`, `KN_Assimilator` (гранаты, Social/Intellectual), `KN_Trader`.
- `naturalEnemy=false`, `permanentEnemy=false`: с игроком стартуют нейтрально,
  иначе не придут торговые караваны. Вражда к остальным — через
  `0_Core/Data/RelationsMatrix.xml` (+Китай, +Патрикратия; −Анархисты, −Монополисты,
  −Выжженные Штаты, −Картель, −Атомный Череп; 0 с прочими).
- C#-этап (`Source/`, сборка `Assemblies/Kenoses.dll`, Harmony): рейды «база +
  модификаторы» (10 базовых рейдов, включая артиллерию, вертолёты, танки,
  «Тяп-ляп» и укреплённый плацдарм, и 16 модификаторов, включая десант, водный
  рейд, залп РСЗО, химиков, ЭМИ-бойцов и зверей;
  комбинирование 2–3 базовых рейдов, мультипликаторы, ночной рейд, техника
  Vehicle Framework/VVE под управлением VRF, последовательность
  «бомбардировка → наступление» для #6/#15/#26 и артиллерии), тиры поселений
  `KenosesCapital` / `KenosesCity` / `KenosesProvince` / 32 типа `KenosesOutpost_*`
  (VOE + Additional Outposts + Factory Add-On), роутинг карт (CBF для
  столицы/городов, KCSG/VBE для провинций, `Base_Faction` для аванпостов),
  экспансия по таймерам (столица раз в 6 ч, 5 городов на столицу, 10 провинций
  на столицу через 6–18 ч, 25 аванпостов на город: первый через 3–9 ч, далее
  каждые 2–6 ч), наполнение баз (ракетные шахты IRBM, турели фортификаций,
  техника VVE), древние городские руины (сайты `AM_CustomSite` через 12–36 ч
  после родительского города/провинции + декор `AM_Ancient*` на картах).
- Rooms (бекрумс), `arsiy.rooms`, — **опциональная** зависимость: в `modDependencies`
  её нет, только `loadAfter`. Если мод установлен, `KenosesBootstrap` в рантайме
  добавляет слой `YellowRooms` в `layerWhitelist` / `arrivalLayerWhitelist` /
  `raidArrivalLayerWhitelist` фракции и шаг `Kenoses_ExpansionSeed` в геншаги слоя,
  а Кенозисы основывают там колонию (до 2 столиц) и используют генераторы Rooms.
  Без Rooms интеграция молча отключается, ошибок в логе нет.
- Доработка рейдов (раунд 2):
  - наземные силы выходят со случайного края карты; IRBM бьёт залпом 2–4 ракет
    только по окраинам колонии (кольцо снаружи застройки), скриптовые обстрелы — тоже;
  - техника красится: авиация, лодки и `VVE_Bunsen` — всегда бежевые, обычные
    машины — случайный из 7 цветов (бежевый + 6 бледных);
  - авиация летает (`KenosesAirSupport`, `KenosesFlyoverThing`, ThingDef
    `KenosesFlyover`): самолёты идут слева направо и сбрасывают парашютистов
    (Handley Page — 50 при «Много»+; Toad — штурмовой пролёт), вертолёты высаживают
    пехоту у колонии и садятся бежевой техникой; #24 «Десант» — 1–3 вылета;
  - #27 «Химики» (`KN_ChemTrooper`, токсичные гранатомёты/гранаты, токс-обстрелы,
    `ToxRain` + `NoxiousHaze` на 6–12 ч), #28 «ЭМИ-бойцы» (`KN_EMP`, только при
    наличии мехов/роботов игрока на карте, в тест-меню блокируется с `NO_ROBOTS`);
  - база #20 «Укреплённый плацдарм» (укрепрайон в 25–40 клетках от контура
    колонии: окопы/колючка/мешки/турели, гарнизон + отдельная штурмовая группа);
  - #29 «Звери» (1–2 вида manhunter из Warg, Boomalope, Wolf_Great, Toxalope,
    Gorilla, Mastodon, Tiger, Alligator + редкий Thrumbo, у края карты);
  - #5 «Огнемётная зачистка»: `KN_Flamethrower` в приоритете жгут деревья, затем
    кусты/посевы; без целей — обычный бой.
- Мод скопирован в `RimWorld\Mods\Faction_Kenoses` (без `Source/`). В игре пока
  не запускался — требуется проверка загрузки, worldgen, карт и рейдов.

## defName всех 17 фракций из DESIGN.md

`Faction_STR`, `Faction_FreeCommunes`, `Faction_Consortium`, `Faction_NorthernDirectorate`,
`Faction_BurnedStates`, `Faction_DigitalMandate`, `Faction_SandsCaliphate`,
`Faction_EconomicForum`, `Faction_VenusProject`, `Faction_IronOrder`,
`Faction_MolePeople`, `Faction_Skyfolk`, `Faction_JewishCommunity`, `Faction_AtomSkull`,
`Faction_Patricracy`, `Faction_Cartel`, `Faction_IceNeedles`.
Плюс `Faction_Kenoses` (раздел 3.18 DESIGN.md) — реализован в `Faction_Kenoses`.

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

