# Задачи: доработка рейдов Кенозисов (раунд 2)

Статусы: `[ ]` — не начато, `[~]` — в работе, `[x]` — готово.

## 1. Спавн с края карты и IRBM по окраинам
- [x] Форсировать `EdgeWalkIn` для рейдов Кенозисов (кроме отложенных) в `Patch_KenosesResolveArriveMode`
- [x] `ApplyExtras`: anchor = `parms.spawnCenter` (край), fallback — случайная входная клетка края; убрать `map.Center`
- [x] Техника/лодки/пехота/укрепления спавнятся у края, развёрнуты к центру
- [x] Вычистить остальные `map.Center` в моде
- [x] IRBM: цели только по окраинам колонии (кольцо снаружи застройки), без `SelectImpactCell`, без центра/колонистов; fallback — прикраевая полоса

## 2. Цвет техники
- [x] `KenosesVehiclePainter` (рефлексия): покраска `DrawColor/Two/Three`, `ResolveGraphics` турелей, `ResetRenderStatus`
- [x] Палитра: бежевый (185,170,145) + 6 бледных (синий, красный, зелёный, чёрный, белый, жёлтый)
- [x] Обычные наземные машины — случайный цвет; авиация, лодки, Bunsen — всегда бежевые
- [x] Применить при каждом спавне техники (и после VRF-лорда при необходимости)

## 3. Авиация
- [x] `KenosesAirSupport` + ThingDef-маркер с `thingClass` из DLL (полёт, отрисовка графики VVE, звук)
- [x] Самолёты (Warbird, Smuggler, Frog, Toad): пролёт слева направо; транспортные сбрасывают десант, Toad — штурмовой пролёт; исчезают за правым краем
- [x] #24 Десант: самолёты больше не спавнятся стоящими; 1–3 вылета с десантом
- [x] Вертолёты (Cherokee, Louie, Mosquito): летят с края вместе с колонной, у колонии высаживают пехоту, садятся в `VehiclePawn` (бежевый, VRF-лорд) или улетают, если нет места
- [x] Убрать `VVE_Toad` из наземных пулов `Artillery`/`RocketSalvo`
- [x] Вылеты при отложенном рейде — с началом фазы штурма

## 4. Новые типы атак
### Хим-атака (#27)
- [x] `KN_ChemTrooper` (противогаз, `Gun_ToxbombLauncher`/`Weapon_GrenadeTox`), теги `KEN_Tox`
- [x] Мультипликатор «Химики»
- [x] Отложенные токс-обстрелы (`Shell_Toxic`/`Bullet_Shell_Tox`)
- [x] Погода `ToxRain` (удержание 6–12 ч, fallback) + условие `NoxiousHaze` разом
### ЭМИ-атака (#28)
- [x] Условие: у игрока на карте есть мехи/роботы (`RaceProps.IsMechanoid`); иначе не выпадает и заблокирована в тест-меню (`NO_ROBOTS`)
- [x] `KN_EMP` (`Gun_EmpLauncher`, `Weapon_GrenadeEMP`), тег `KEN_EMP`, мультипликатор «ЭМИ-бойцы»
- [x] Отложенные ЭМИ-залпы `Shell_EMP` по мехам/турелям
### База #20 «Укреплённый плацдарм»
- [x] `LordJob_KenosesFoothold` + джобы стройки/обороны
- [x] Выбор плацдарма на подходе к колонии (не в центре)
- [x] Стройка укреплений: `VFES_Trench`, `VFES_BarbedWire`, `FT_Sandbag`/`Sandbags`, `Barricade`, турели (`VFES_Turret_SentryGun` и т.п.) с фолбэком
- [x] Гарнизон держит плацдарм, отдельная группа штурмует
### Животные (#29)
- [x] Пул: Warg, Boomalope, Wolf_Great, Toxalope, Gorilla, Mastodon, Tiger, Alligator, Thrumbo (редко)
- [x] 1–2 вида за рейд, спавн у края, manhunter, мультипликатор «Звери»

## 5. Огнемётчики жгут деревья
- [x] `KenosesArson`: пометка `KN_Flamethrower` при активном #5
- [x] Prefix `JobGiver_AIFightEnemy.TryGiveJob`: приоритет — горючие растения (сначала деревья), `AttackStatic`
- [ ] Проверить в игре поджог растения пламенем VWE; при необходимости — точечное возгорание

## Общее
- [x] `KenosesConstants`: id 20, 27, 28, 29
- [x] `KenosesRaidPlan`: веса, `BuildForcedPlan`, `BuildExtraSquads`, оптимизация `PickModifierSubset`
- [x] `KenosesTestMenu`: кнопки 20/27/28/29, блокировка #28, подсказки, сводка
- [x] Хоткей G+2 перенесён в `UIRoot.UIRootUpdate` (`Input.GetKeyDown`/`inputString`), а не в `UIRootOnGUI` (события `KeyDown` могли не доходить)
- [x] `KenosesPendingRaid`/`KenosesWorldComp`: поля и логика новых эффектов
- [x] Локализация Keyed EN/RU, DefInjected, XML
- [x] Документация: DESIGN.md, MOD_INTERACTIONS.md, README.md (+ синхронизация в RimWorldFW)
- [x] Сборка 0 ошибок/предупреждений, проверка XML и локализации, деплой

## 6. Машины из дополнительных модов
- [x] About.xml: `loadAfter` для Utility Vehicle, HUMVEE, CV90, Titan Vehicles (Continued), GTek's (MaxxPro/Forester/F-150), Snow Crawler, Alpha Vehicles
- [x] `KenosesVehiclePools`: пулы расширены (опциональные моды фильтруются по наличию дефов)
  - Tank: CV90, MaxxPro; Titan Warchief/Superchief — только при градации «Много»+
  - Moto: HUMVEE, MaxxPro, Utility Vehicle, Forester, F-150, Snow Crawler (зимой)
  - TyapLyap: 10 машин Alpha Early Cars + Utility Vehicle/Forester/F-150, зимой 60–70% небоевых — Snow Crawler
  - Helicopter: Titan Avenger — только «Много»+; Boat: Titan Conquistador — только «Много»+
  - Desant: + 8 самолётов Alpha Early Flight (Handley Page — тяжёлый бомбардировщик)
- [x] Alpha Early Flight: полётный пролёт (в рамках п.3), Handley Page сбрасывает 50 солдат за раз только при градации «Много»+
- [ ] Проверить в игре спавн/цвета новых машин (особенно Titan 5x14/7x20)

## Примечания по реализации
- #5: патч — prefix `JobGiver_AIFightEnemy.TryGiveJob` (а не postfix): при наличии растения сразу возвращает готовый `AttackStatic`, иначе пропускает ваниль. Окно активности — 5 игровых часов с момента старта наземной фазы рейда.
- #20: приоритет фортификаций — `VFES_Trench`/`VFES_BarbedWire`/`VFES_Turret_Minigun` → `FT_Sandbag` → ваниль `Sandbags`/`Barricade`/`Turret_MiniTurret`/`Turret_Autocannon`.
- #27: без Biotech тег `KEN_Tox` заменяется запасным `ShortShots` (патч `KenosesWeaponTags.xml`), `ToxRain`/`NoxiousHaze` запускаются только при наличии соответствующих дефов.
- Всё перечисленное собрано (0 ошибок / 0 предупреждений), XML валиден, локализация EN/RU синхронна (245 ключей), задеплоено в `RimWorld\Mods\Faction_Kenoses` и рабочую папку; проверка в игре не выполнялась.

## Раунд 3 (реализовано)
- [x] Спавн рейдов Кенозисов с края карты (`EdgeWalkIn`), anchor только от заспавненных пешек / `KenosesStrikeTargets.TryFindAnchorCell`, без `map.Center`
- [x] Отложенные рейды (ночь/барраж): сброс флагов `barragePhasePending`/`deferredToNight`, таймауты, аварийный `SpawnFallback`
- [x] Барраж ускорен (старт 45–60 тиков, интервал 5–8, пауза 60–120, кап 15 с), градация «Мы нашли нефть!» 100–250 ракет
- [x] Вертолёты/самолёты/лодки: вызовы `LaunchHelicopters`/`LaunchPlanes`/`KenosesBoats`, бежевая покраска и координатор удержания/перекраски
- [x] Автомобильные моды: жёсткие `modDependencies` (10 модов), убран дубль Titan из `loadAfter`
- [x] Плацдарм #20: шкала `Construction`, непрерывные линии окопов/проволоки/мешков, стальные бункеры, генераторы/батареи/провода/турели, отдельный гарнизон
- [x] Огнемётчики #5: дальние деревья (≥50% радиуса), 3 залпа, КД 30 с, затем поджог построек/поселений игрока
- [x] Градации: бомжи #21 (10–500, оранжевые пижамы, без оружия), «Зоопарк» #19 (до 250, не враждебны Кенозисам), РПГ-бойцы #30, #15 супер-редкий (вес 0.2)
- [x] Гранатомётчики #7 и РПГ #30 бьют только по постройкам игрока; снайперы #9 в капсулах; химзащита #27 всем кроме бомжей
- [x] Шаманские события #22: 9 явлений, 3 дня до + 2 после, уведомления, редкие комбинации 2–3, вкладка/кнопки в G+2
- [x] Локализация EN/RU синхронна (274 ключа), XML валиден, сборка 0/0, DLL задеплоена
- [ ] Проверить в игре: спавн с края, старт наземной фазы барража, цвета вертолётов/танков, плацдарм, шаманские события, лодки/самолёты

## Раунд 4 (исправления по скриншотам и логам)
- [x] G+2: раздел «база баз» (рейды 1–4, 10) вынесен отдельным блоком выше остальных базовых рейдов (`HqChoiceIds`, `KN_TestMenu_Raids_Step1Hq`)
- [x] Огнемётчики #5: резервирование целей (`KenosesArson.ReservedTargets`), разброс по `thingIDNumber`, пауза 90 тиков, после 4 залпов — саботаж построек; огнемётчики не стреляют в одну точку
- [x] Вертолёты/самолёты: собственная графика `KenosesAircraftGraphic` (шейдер `VehicleFramework/ShaderRGB`, `_ColorOne/Two/Three`, маски `*_m`, бежевая палитра), полёт с высотой и покачиванием (`baseAltitude`, `bobPhase`); убраны белые/невидимые текстуры
- [x] Тяп-ляп #19 и РСЗО #26: `KenosesVehiclePainter` больше не вызывает `Notify_ColorChanged` до создания материалов (`IsMaterialCached`), только `DrawColor*` + `ResolveGraphics` + `ResetRenderStatus`
- [x] Хобо #21: фильтр `PawnKindDef` (без мехов, инсектоидов, creepjoiner, абилок, ксенонаборов, мутантов, боссов), `StripAbilities`, безопасная клетка спавна, `MakeApparel` со стаффом по умолчанию и `DesiredColor`+`Recolor()`; рейд без отступления (`canTimeoutOrFlee=false`, `canKidnap=false`, `canSteal=false`, `raidNeverFleeIndividual=true`)
- [x] Плацдарм #20: новая планировка (длинная проволока дальше и ниже, зигзаг окопов, мешки с разрывами, раскиданные дома 5×5, стальные бункеры, 2 ряда турелей, генераторы/батареи/провода); приоритет строительства домов у сапёров (`FindFrame` — сначала каркасы стен/дверей домов)
- [x] Плацдарм #20: `SetForbidden` только для `CompForbiddable` (устранены ошибки Wall/Trench/BarbedWire/Battery), `Barricade`/фортификации создаются со стаффом по умолчанию
- [x] Десант #24: самолёты рисуются через `KenosesAircraftGraphic` (были невидимы из-за белой `Graphic_Multi`)
- [x] Бронерейд: спавн техники через VRF-формацию (`VehicleSpawner.GenerateVehicle`, `VehicleCrewUtility.FillRole`, `CalculateFormationCells`, `GetSafeSpawnCell`, `FinalizeSpawn`), свободные клетки с проверками, топливо; гард `KenosesVrfPatches` — блок `CrewManager.CheckRetreat` и memo `RaidNaturalExit` для техники Кенозисов
- [x] Прочие ошибки: спавн пехоты через `TryRandomClosewalkCellNear` с проверками границ/проходимости (устранён `IndexOutOfRangeException` у Luenchen/абилок), фильтр `LoneGenius`/creepjoiner, `VAE_Apparel_Jumpsuit` со стаффом и корректной покраской
- [x] Сборка 0 ошибок / 0 предупреждений, XML валиден, EN/RU Keyed синхронны (274/274), DLL задеплоена
- [ ] Проверить в игре: «база баз» в G+2, стрельбу огнемётчиков по разным целям, текстуры/полёт вертолётов и самолётов, плацдарм, хобо, бронерейд и РСЗО

## Раунд 5 (авиация и плацдарм)

- [x] Авиация: реальные `VehiclePawn` VVE вместо маркера-муляжа — `KenosesReflection.CreateHoverAircraft` (спавн через `VehicleSpawner.GenerateVehicle`, `VRF_VehiclePreparation.AddInstanceHover` через рефлексию: `CompVehicleHover`, `flightType` Hover/Airplane, скорость, кривая вращения винтов), `FillHoverAircraftCrew` (полный экипаж: пилоты в слоты `HandlingType.Movement`, десант в остальные слоты, `VehiclePawn.TryAddPawn` до спавна), `RefuelVehicle`
- [x] Авиация: `KenosesFlightCoordinator` (тикающий `Thing` из `KenosesFlyover.xml`) ведёт вылеты: задержка → спавн у левого края с `Rot4.East` → `ActivateHoverNPC` + `SetTarget` → высадка десанта `DisembarkPawn` на цели (боевой пролёт `VVE_Toad` — `GenExplosion` по колонии) → `DutyDefOf.ExitMapBest` + `TryExitMapForNPC` → уход за край/`ExitMap` (страховой таймаут 2400 тиков) → автоудаление координатора
- [x] Авиация: `LaunchPlanes`/`LaunchHelicopters` используют реальный координатор при наличии VRF/`CompVehicleHover`; старый маркер `KenosesFlyover` оставлен только как fallback
- [x] Авиация: бежевая покраска через `KenosesVehiclePainter.ApplyColor`, скорость 13.5 (самолёты) / 9.5 (вертолёты), `DropPodUtility.DropThingsNear` для десанта, не влезшего в салон
- [x] Плацдарм #20: дома 5×5 и бункеры спавнятся готовыми (`TrySpawnFinishedThing`: стены/двери/пол/крыша/сталь), без `Blueprint`/`Frame` — сапёры больше не «застревают» на пустых каркасах; исправлена ориентация двери бункера
- [x] Плацдарм #20: три варианта длины фронта (`short`/`medium`/`long`, ролл взвешен по `grade`) — масштабируются `halfLen`, `houseCount`, `turretCount` и шаг турелей; лог пишет `front` и `scale`
- [x] Сборка 0 ошибок / 0 предупреждений, XML 20/20, EN/RU Keyed 274/274, DLL задеплоена в игру и рабочую папку
- [ ] Проверить в игре: реальные самолёты/вертолёты летят, винты вращаются, десант высаживается и штурмует, техника уходит за край, в `Player.log` нет ошибок Кенозисов
- [ ] Проверить в игре: на плацдарме нет зависших каркасов, дома готовые, длина фронта различается между рейдами


## Раунд 6 (исправления по скриншотам и логу)

- [x] Хим-смог: Harmony-префиксы `Patch_KenosesNoxiousHazeThing`/`Patch_KenosesNoxiousHazeCell` на `NoxiousHazeUtility.IsExposedToNoxiousHaze(Thing)` и `(Thing, IntVec3, Map)` — для null/неспавненных существ и невалидных клеток/карт возвращают `false` (устранён NRE `Exception ticking Mosquito/Avenger/Cherokee` у пассажиров в `VehicleRoleHandler`)
- [x] Авиация: убраны `DutyDefOf.ExitMapBest`/`TryExitMapForNPC`-уход в world pawns; `KenosesFlightCoordinator.BeginExit` только сбрасывает duty, `TickDeparting` по достижении края/таймауту делает `DeSpawn(DestroyMode.Vanish)` и очищает `s.vehicle`/`pilotIds`; `DiscardUnspawnedAircraft` не вызывает `Destroy` у неспавненной машины (устранены `Exception ticking world pawn Cherokee` и `Tried to queue null region (Vehicles)`)
- [x] `SpawnPawnNearVehicle`: Harmony-префикс `Prefix_SpawnPawnNearVehicle` проверяет `vehicle.Spawned && map != null && PositionHeld.InBounds(map)`/`OccupiedRect`; при невалидной машине безопасно высаживает пешку на ближайшую свободную клетку (устранён NRE при `DisembarkPawn`/эджекте из-за психического срыва)
- [x] Окраска техники: `KenosesVehiclePainter.PickColor` всегда возвращает `Beige` (185,170,145); `KenosesAirCoordinator.RepaintVehicles` красит все машины без фильтра `MustBeBeige` (устранён разнобой цветов)
- [x] VRF «машины бросили»/«пешки стоят»: `KenosesVrfPatches` — префикс `CrewManager.CheckAbandonment`, префикс `LordToil_VehicleSearchAndDestroy.UpdateAllDuties` (переписан на `AssignKenosesDuties`: машины не снимаются с лорда; транспорт получает `VRF_VehicleTransport`, вооружённый транспорт — `VRF_VehicleArmedTransport`, остальные — `VRF_VehicleSearchAndDestroy`; пехота — `VRF_InfantryAssault_Transport` при наличии транспорта с пассажирскими слотами, иначе `VRF_InfantryAssault`; `updatingDuties` выставляется через рефлексию для избежания рекурсии), `Patch_KenosesBlockVehicleExitMap` блокирует переход в `LordToil_VehicleExitMap`, ранее установленные префиксы `CheckRetreat`, `RaidNaturalExit` и VRF-лорд сохранены
- [x] «Пешки стоят на месте»: отключено удержание пехоты `KenosesAirCoordinator.HoldTroops` (ранее вешало `JobDefOf.Wait` каждые 30 тиков на 150–210 тиков); пехота идёт и стреляет вместе с рейдом сразу
- [x] «started 10 jobs in one tick»: следствие снятия машин с VRF-лорда и удержания `Wait`; устранено гардом VRF-лорда и отключением `HoldTroops`
- [x] Хим-рейд: `KenosesWorldComp.StartToxEvent` запускает только `NoxiousHaze` (без `ToxRain`), `ApplyToxWeatherNow` удалён, `ProcessToxWeather` оставлен только для очистки старых сохранённых таймеров; обновлён `KN_TestMenu_Raids_ModTip_27` (RU/EN)
- [x] Хим-рейд: `HediffDef KN_ChemTrail` (`Defs/HediffDefs/Kenoses_Hediffs.xml`, скрытый, `HediffWithComps`) + `HediffCompProperties_ChemTrail`/`HediffComp_ChemTrail` (`KenosesChemTrail.cs`): раз в ~30 тиков добавляет `GasType.ToxGas` в клетку пешки и позади неё (`GasUtility.AddGas`); `KenosesHazards.ApplyChemTrails(pawns)` назначает хедифф случайным ~20% бойцов-гуманоидов хим-рейда (кроме хобо и машин) в `ApplyExtras`
- [x] Плацдарм #20: стены домов и бункеров спавнятся каркасами `Frame` с заранее доставленными материалами (`TrySpawnFrame`: `ThingMaker.MakeThing(def.frameDef, stuff)`, заполнение `resourceContainer` по `TotalMaterialCost()`, `SetFactionDirect`, `SetForbidden(false)`), сапёры достраивают их через `JobDefOf.FinishFrame` постепенно; двери/полы/крыши, турели, генераторы, мешки/окопы/проволока остаются готовыми; `FindFrame` определяет дома по `f.def.entityDefToBuild` (Wall/Door)
- [x] Сборка 0 ошибок / 0 предупреждений, XML 21/21, EN/RU Keyed 274/274, DLL `b340060d214790520fd6c8782209c487` (260096 байт) задеплоена в игру и рабочую папку
- [ ] Проверить в игре: пешки идут и стреляют сразу, машины едут и воюют с рейдом, цвет техники единый бежевый, пехота не стоит с `Wait`, химики распыляют токс-газ, плацдарм строится постепенно, в `Player.log` нет ошибок NoxiousHaze/world pawn/Disembark/null region
