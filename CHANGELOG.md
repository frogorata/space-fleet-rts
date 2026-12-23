# История версий

## 0.9.17 · 23 декабря 2026

- Убраны вкладка «Модели» и загрузка наборов PNG из тестовой версии 0.9.16. Корабли и сооружения используют встроенную графику с автоматической стыковкой обшивки. Сохранённые чертежи и файлы наборов остаются на диске.
- Исправлена тень Сатурна на кольцах. Направление света и наклон колец теперь определяют форму тени в обе стороны. В просветах между кольцами свет попадает на планету.
- Архив для Windows включает русскую и английскую версии лицензии сообщества.
- Removed the experimental Models tab and PNG pack loader from 0.9.16. Ships and structures use built-in art with automatic hull connections. Saved blueprints and pack files remain on disk.
- Saturn and its rings now cast shadows on each other according to the light direction and ring tilt. Sunlight reaches the planet through gaps in the rings.
- The Windows archive includes the community license in English and Russian.

## 0.9.16 · 23 декабря 2026 · Экспериментальная ветка / Experimental branch

- В главном меню откройте «Настройки → Модели», чтобы создать или подключить набор PNG. Можно сравнить оригинал с двумя командными расцветками и проверить стыки обшивки до применения.
- Первый формат включает 69 шаблонов, палитру команд и необязательные изображения для дальнего вида. Моды меняют только внешний вид. Параметры оружия, размеры блоков и физика прежние.
- Open Settings → Models from the main menu to create or load a PNG pack. Compare the original with two team colors and inspect hull connections before applying.
- Format 1 includes 69 templates, a team palette and optional distant views. Visual mods leave weapon stats, module footprints and physics unchanged.

## 0.9.15 · 23 декабря 2026 · Экспериментальная ветка / Experimental branch

- «Патруль» позволяет выбрать от 2 до 16 точек на карте и мини-карте. Первый и последний клики задают концы маршрута, Shift+ЛКМ добавляет промежуточные точки. Корабли возвращаются к первой точке и повторяют маршрут.
- Обновлены пиксельные модели штабов, станций, шахт и турелей. Шахты показывают процесс добычи. Ствол артиллерийской турели возвращается после выстрела за 0,42 с вместо 0,16 с. Перезарядка прежняя.
- При отдалении на повреждённых модулях сохраняются следы попаданий и обгоревшие края каркаса.
- Шахта T1 стоит 180 сплава. Улучшения добычи T2 и T3 стоят 380 и 1450 соответственно. Доход и цены защитных улучшений сохранены.
- Patrol now loops through 2–16 points on the map or minimap. Left-click the first and last points and Shift-click to add intermediate waypoints.
- Updated headquarters, station, mine and turret sprites. Mines show extraction in motion. Artillery turret recoil now lasts 0.42 s instead of 0.16 s, with the same reload time.
- Impact scars and burned frame edges remain visible at lower zoom levels.
- T1 mines cost 180 alloy. T2 and T3 production upgrades cost 380 and 1,450 respectively. Income and defensive upgrade costs are unchanged.

## 0.9.14 · 22 декабря 2026 · Экспериментальная ветка / Experimental branch

- Конструктор получил увеличенную сетку 11×11, фильтры модулей, отдельную колонку цен и шкалы клеток и бюджета. Описание выбранной детали остаётся на экране при прокрутке.
- В меню, настройках, истории матчей, лобби и интерфейсе боя используется единое тёмное оформление с бирюзовой подсветкой. Старые настройки светлой темы игнорируются.
- «Новая игра» зарезервирована для сюжетной кампании и пока недоступна. Для игры с ИИ выберите «Сражение», для игры с друзьями — «Мультиплеер». Отдельная кнопка кооператива убрана.
- The designer has a larger 11×11 grid, module filters, a price column and meters for cells and budget. Selected part details stay visible while scrolling.
- Menus, settings, match history, lobbies and the in-game interface share a dark palette with turquoise highlights. Older light theme preferences are ignored.
- New game is reserved for the upcoming campaign. Use Skirmish for AI matches and Multiplayer to play with friends. The separate Co-op button was removed.

## 0.9.13 · 22 декабря 2026 · Экспериментальная ветка / Experimental branch

- Главное меню получило пиксельную планету с рассветом, движущейся пылью и вихрем. При запуске меняются палитра и рельеф. Слева подсвечивается выбранный раздел, справа открываются режимы, история матчей и настройки.
- «Новая игра» запускает «Истощение» против ИИ. «Кооператив» предлагает комнату для двух союзников против двух ботов. Состав можно менять до старта.
- Пересобраны девять штатных кораблей T1–T3. У брони и каркаса появились рельефные края, под башнями — тени. Из-за нового состава модулей стоимость и характеристики штатных кораблей изменились. Стартовый сборщик сохранён.
- После прямого попадания за разрушенным блоком может остаться обгоревший каркас с разрывом со стороны удара. Он виден в сетевой игре и на обломках, исчезает при ремонте или потере опоры. Дополнительной прочности и сплава он не даёт.
- The pixel-art menu features a desert sunrise, drifting dust and a storm. Terrain and colors vary on launch. Select a section on the left to open play modes, match history or settings on the right.
- New game starts Attrition against the AI. Co-op offers an editable room for two allies against two bots.
- Nine stock designs across T1–T3 have new layouts, costs and stats. The starting Builder is unchanged. Hull and armor edges have more depth and turrets cast shadows.
- A destroyed module can leave a burnt frame torn on the impact side. Frames persist online and in wreckage until repaired or detached. They provide no extra armor or salvage.

## 0.9.11 · 21 декабря 2026

- Длинное название постройки переносится на кнопке сборщика. При выборе лазерного перехватчика панель остаётся в границах экрана и кнопка «Помощь» доступна.
- Детали «Скат · Основа» и «Скат · Край» образуют общий наклон 2×1. На каркасе вместо полос появились угловые метки цвета команды. В светлой теме исправлено исчезновение текста при наведении на включённый переключатель.
- Броня и каркас стыкуются по форме соседних деталей с учётом поворота и отражения. Панцирь 2×2 получил усиленную окантовку. После отрыва блока открытые края соседних деталей снова видны. Баланс и расчёт попаданий сохранены.
- В конструкторе можно рисовать и стирать протягиванием, заменять и копировать детали, отменять и повторять правки, менять масштаб и сдвигать корабль целиком стрелками без Ctrl. Добавлены подсветка ошибок, прочность блоков, секторы огня, связность и предпросмотр без сетки.
- «Испытать корабль» открывает отдельную песочницу с мишенью и замером DPS. Можно испытать допустимый черновик без сохранения и вернуться к редактированию.
- Long structure names wrap on the builder button. Selecting the laser interceptor keeps the sidebar and the Assist button on screen.
- Ramp · Root and Ramp · Tip form a continuous 2×1 slope. Team-colored corner marks replace hull stripes. Checked switches keep their labels visible on hover in the light theme.
- Hull and armor seams follow neighboring shapes, rotations and flips. Heavy 2×2 plates have reinforced rims. Exposed edges reappear when a part detaches. Balance and hit detection are unchanged.
- Drag to paint or erase, replace or sample parts, undo or redo edits, zoom and shift the whole ship with the arrow keys alone. The designer highlights placement errors and offers module HP, firing arcs, connections and a grid-free preview.
- Test ship opens a separate sandbox window with a DPS target. Try a valid draft without saving and return to the same design.

## 0.9.10 · 19 декабря 2026

- Пулемёты оставляют короткие трассеры. Пушки стреляют металлическими снарядами, артиллерия — тяжёлыми снарядами с длинным следом. У ракет появились стабилизаторы и сопло, у бластеров — светящиеся заряды. Лазер подсвечивает точку контакта, импульс рельсотрона оставляет затухающий след.
- Добавлены дульные вспышки и отдача поворотных орудий. Броня высекает светлые искры, корпус вспыхивает, щит расходится голубой волной. Вдали эффекты упрощаются. Характеристики оружия и момент нанесения урона сохранены.
- В песочнице откройте **F2 → Испытание оружия**. Мишень показывает общий урон и число попаданий всех команд с начала замера. DPS рассчитывается за последние 5 игровых секунд. Счётчики можно сбросить, мишень — перенести или убрать.
- Machine guns fire short tracers, cannons fire metal shells and artillery leaves a longer trail. Missiles have fins and engine nozzles, blasters fire glowing bolts, lasers light up their contact point and railguns leave a fading wake.
- Added muzzle flashes and rotating gun recoil. Armor throws bright sparks, hulls flash orange and shields ripple blue. Effects simplify at a distance. Weapon stats and damage timing are unchanged.
- In Sandbox, open **F2 → Weapon test**. The target shows total damage, hit count and rolling DPS across all teams over 5 game seconds. Reset the counters, move the target or remove it.

## 0.9.9 · 19 декабря 2026

- В песочнице доступно восемь команд. До старта можно добавить до семи ИИ. Ручные приказы больше не отключают ИИ. При размещении флота задайте направление, протянув мышь с зажатой ЛКМ.
- В F2 появились статистика матча и команда «Уничтожить всех». Она оставляет старые руины и новые обломки. Полная очистка карты доступна отдельно.
- Штабу можно назначить цель и очередь целей. После потери штаба уцелевшие постройки владельца становятся заброшенными, их можно разобрать на сплав.
- Добавлены скорости ×8 и ×16. Предупреждение можно отключить в настройках.
- Sandbox supports eight teams and up to seven AI opponents before launch. Manual orders leave AI enabled. Drag with the left mouse button to set fleet facing during placement.
- F2 now offers match statistics and **Destroy all**, which preserves existing ruins and leaves fresh wrecks. **Clear map** still resets the battlefield.
- HQs accept manual targets and queued fire orders. When an HQ falls, its owner's remaining structures become abandoned and can be salvaged.
- Added ×8 and ×16 speeds with an optional warning in Settings.

## 0.9.8 · 19 декабря 2026

- В одиночной песочнице появилась панель F2. Выберите одну из четырёх команд, разместите корабли по готовым или собственным чертежам, постройки любого уровня или штаб с ИИ. Щелчок по чужому кораблю переводит всю его команду на ручное управление.
- У каждой команды свой запас в 640 сплава, действующий штаб даёт 5 сплава в секунду. Обычные заказы и строительство оплачиваются, размещение через панель бесплатно. Можно выдать ещё 1000 сплава, точечно удалить объект или очистить карту с подтверждением.
- Press F2 in solo Sandbox to place ships, structures of any tier or an AI headquarters for one of four teams. Use built-in or custom designs. Click another team's ship to switch the entire team to manual control.
- Each team starts with 640 alloy. An active HQ generates 5 alloy per second. Regular orders and construction cost alloy. Panel placement is free. Grant 1,000 alloy, erase a single object or confirm a full map reset.

## 0.9.7 · 19 декабря 2026

- Разрушенная шахта занимает месторождение до зачистки. Снижена добыча T1 и T2. Промышленная шахта T3 даёт 28 сплава в секунду, оборонная T3 получила мини-пушку и 1800 HP. Мощность одного строительного блока снижена вдвое.
- Двойной щелчок выделяет однотипные постройки на экране. Shift + ЛКМ добавляет или убирает постройку. В группе верфей разных уровней стоимость улучшения учитывает только подходящие свободные верфи.
- Турели сопровождают цель во время перезарядки. Зенитка перезаряжается 0,42 с, для перехвата целой ракеты нужны два попадания. Ракеты обжигают соседние блоки. Обломки сохраняют гарь и пробоины. Фоновые планеты и кольца стали темнее.
- Mine ruins block a deposit until salvaged. T1 and T2 mines produce less alloy. The T3 industrial mine yields 28 alloy per second. The T3 defense mine has a small gun and 1,800 HP. Each fabricator now works at half its previous rate.
- Double-click to select matching buildings on screen. Shift + click toggles individual buildings. Mixed shipyard groups show separate upgrade costs for eligible yards at each tier.
- Turrets track targets while reloading. Flak reloads in 0.42 seconds and needs two hits to destroy an intact missile. Missile impacts scorch adjacent modules. Wrecks retain burns and hull breaches. Background planets and rings are dimmer.

## 0.9.6 · 19 декабря 2026

- Кнопка «Помощь» подключает сборщиков ко всему оставшемуся плану стройки. Цели зачистки пронумерованы. Shift + ПКМ по точке после обломков добавляет полёт в конец очереди.
- Shift + ЛКМ добавляет турели и станции к выделению для группового улучшения. При нехватке сплава кнопка улучшения штаба становится серой. Турели показывают ход перезарядки. После часа матча таймер и статистика показывают часы.
- У штаба Т2 новый бронированный корпус. На картах появились три варианта пиксельных руин. После боя руины сохраняют тип постройки, улучшения, пробоины и направление орудия. Из них можно собрать сплав. Толщина линий сетки учитывает экранный масштаб, а мелкая сетка плавно исчезает при отдалении.
- Assist assigns builders to the remaining sites in another builder’s plan. Numbered rings show salvage targets. Shift + right-click a destination to fly there after salvage.
- Shift + left-click adds turrets and stations to a group for upgrades. The HQ upgrade button turns gray when alloy is short. Turrets show reload progress. The match timer and statistics display hours for long matches.
- The T2 HQ has a new armored hull. Maps feature three pixel-art ruin variants. Salvageable wrecks retain the building type, upgrades, hull breaches and weapon heading. Grid lines keep a minimum screen width and the finer grid fades when zooming out.

## 0.9.5 · 19 декабря 2026

- Тяжёлые попадания срывают обшивку и разрывают рёбра каркаса кораблей и построек. Из пробоин вырываются огонь и искры. Края двух пробоин остывают независимо за четыре игровые секунды. Ремонт закрывает повреждения.
- При гибели крупных кораблей и станций за первой вспышкой следуют вторичные взрывы. Вдали мелкие эффекты упрощаются. Для ускорения больших боёв игра повторно использует кадры взрывов, данные о соседних блоках и положение кораблей при расчёте столкновений.
- Heavy hits tear off plating and break the exposed frame on ships and structures. Fire and sparks escape through breaches. The two impact sites cool independently over four seconds of game time. Repairs close the breaches.
- Large ships and stations erupt in a series of explosions. Distant battles use fewer small effects. Explosion frames, hull tile connections and ship positions during collision checks are reused to reduce work in large battles.

- Планеты уменьшаются при отдалении камеры и смещаются медленнее флота. За краем сектора продолжается звёздное небо. Тонкая линия с отметками показывает границы игровой зоны в обеих темах.
- Planets shrink as you zoom out and move more slowly than the fleet. Stars extend beyond the sector, with a thin marked line showing the playable boundary in both themes.

## 0.9.4 · 18 декабря 2026

- Добавлены пять карт — «Мёртвая зона», «Забытый бастион», «Великая пустота», «Кольцо Сатурна» и «Последний рубеж». В лобби видны все девять карт, их размеры и число точек.
- Нейтральная оборона атакует все команды. Пока охрана не уничтожена, точку нельзя захватить или застроить шахтой. ИИ умеет расчищать путь к первому месторождению.
- Сборщики разбирают разрушенные станции, остовы кораблей и остатки охраны на сплав. На четырёх картах появились крупные пиксельные планеты с параллаксом.
- Added Dead Zone, Forgotten Bastion, The Great Void, Saturn’s Ring and Last Stand. The lobby shows all nine maps, their dimensions and node counts.
- Neutral defenders engage every team and block capture and mining until destroyed. Bots can clear a guarded first deposit.
- Builders can salvage ruined stations, ship hulls and defeated guards for alloy. Four maps feature large pixel art planets with parallax.

## 0.9.3 · 18 декабря 2026

- Пробел включает тактическую паузу. Можно перемещать камеру, выбирать корабли и отдавать приказы. Esc и кнопка «Меню» открывают меню отдельно.
- Кнопки у таймера и клавиши − / + переключают скорость от ×0,25 до ×4. Клавиши можно переназначить.
- В сети для паузы, продолжения и смены скорости нужно согласие всех подключённых игроков. Голосование длится до 20 секунд.
- Space toggles tactical pause. Pan the camera, select ships and issue orders while paused. Esc and the Menu button open a separate match menu.
- Adjust game speed from ×0.25 to ×4 with the clock controls or rebindable − / + shortcuts.
- Online, all connected players must agree to pause, resume or change speed. Votes last up to 20 seconds.

## 0.9.2 · 18 декабря 2026

- В «Истощении» ИИ начинает с шахты, если доступна руда, затем строит верфь. Бот улучшает шахты и оставляет сплав на завершение строек.
- ИИ ставит турели у штаба и шахт, восстанавливает оборону после потерь и отправляет свободные боевые корабли на помощь шахтам.
- Улучшение штаба до T2 стоит 10 000 сплава. Завершённый откат возвращает 5 000.
- In Attrition, the AI builds a mine before its shipyard when ore is available. It upgrades mines and sets aside alloy to finish construction.
- The AI places turrets near its HQ and mines, replaces lost defenses and sends idle warships to protect mines under attack.
- The T2 HQ upgrade costs 10,000 alloy. A completed downgrade refunds 5,000.

## 0.9.1 · 18 декабря 2026

- Турели показывают дальность и принимают очередь целей по Shift + ПКМ. Сборщики чинят корабли и ускоряют работу верфей.
- Штаб можно улучшить до T2. Откат улучшений занимает время, возврат сплава происходит после завершения.
- Исправлено смещение центра корабля относительно чертежа. Пробоины остаются со стороны попадания, вспышки одновременных попаданий объединяются. У ракет появился огненный след.
- В главном меню доступна локальная история последних 20 завершённых матчей с графиками.
- Selected turrets show range and accept queued targets with Shift + right-click. Builders repair ships and accelerate shipyards.
- HQs can upgrade to T2. Downgrades take time and refund alloy on completion.
- Ships are centered on their designs. Scars stay on the impact side, overlapping flashes merge and missiles leave fiery trails.
- The main menu keeps charts for the last 20 completed matches on this device.

## 0.9.0 · 17 декабря 2026

- У построек и корабельных модулей единый размер пикселя на карте. Верфи T2 и T3 сохранили габариты, получили новые секции и более детальные направляющие.
- Попадания оставляют следы на обстрелянном борту. При тяжёлом уроне срываются пластины, раскаляются края пробоин и проступает каркас. Ремонт восстанавливает обшивку.
- Следы повреждений синхронизируются в сетевой игре. Прочность, броня и стоимость ремонта остались прежними.
- Structures and ship modules share one pixel scale. T2 and T3 yards keep their footprint and gain new bays and finer rails.
- Hits scar the side facing the attack. Heavy damage tears off plates, exposing the frame and glowing edges. Repairs restore the plating.
- Impact marks sync in multiplayer. Health, armor and repair costs are unchanged.

## 0.8.2 · 17 декабря 2026

- В доке виден заказанный корабль. Два лазера собирают его по блокам от каркаса к краям. Если выход занят, готовый корабль ждёт в доке.
- Модели верфей T2 и T3 увеличены на 20% и 45% соответственно. Область выбора и место выхода кораблей учитывают новые размеры.
- Twin lasers assemble the ordered ship module by module, starting at the frame. If the exit is blocked, the finished ship stays visible in the dock.
- T2 and T3 yard models are 20% and 45% larger respectively. Selection and launch clearance now account for the larger docks.

## 0.8.1 · 17 декабря 2026

- Строитель выбирает постройки по значкам с ценами. СКМ или B повторяет выбор. Одинаковые постройки объединены в панели выделения. При остатке боезапаса до 20% появляется предупреждение.
- Щиты защищают только от энергетического урона. Добавлены корабельный защитный лазер T2, малый лазерный перехватчик и две ступени артиллерийской турели.
- Станции пополняют боезапас бесплатно в радиусе 350. Платный ремонт можно отключать у отдельных станций и групп.
- Builders can place structures from priced icons and repeat with middle-click or B. Matching structures stack in the selection panel. Ammo warnings appear at 20% or less.
- Shields absorb energy damage only. Added a T2 ship point-defense laser, a small laser interceptor station and two artillery turret tiers.
- Docks refill ammo for free within 350 units. Paid repairs can be switched on or off for individual docks or groups.

## 0.8.0 · 17 декабря 2026

- Новые пиксельные модели баз, шахт, верфей, станций и турелей. Уровни и ветки улучшений различаются силуэтом и огнями. Обновлены корабельные пушки.
- New pixel art for bases, mines, shipyards, support stations and turrets. Silhouettes and lights distinguish upgrade branches and tiers. Updated ship weapons.

## 0.7.2 · 17 декабря 2026

- В тёмной теме поле боя, мини-карта и превью карт получили чёрный фон. В светлой теме сохранён светлый космос.
- The dark theme now uses a black background for the battlefield, minimap and map previews. The light theme keeps its original pale sky.

## 0.7.1 · 17 декабря 2026

- При смене постройки в списке сразу меняется и чертёж под курсором. В тесной застройке корабли точнее находят проходы и проходят повороты.
- В конструкторе появились подсказки при наведении, отражение по горизонтали (F) и вертикали (V), а также режим симметрии. Ориентация деталей сохраняется в чертеже.
- Крестик на карточке отряда освобождает номер и сохраняет текущее выделение.
- The active building preview follows the builder menu immediately. Ships can navigate tighter gaps between structures.
- The ship designer now shows part details on hover, supports horizontal (F) and vertical (V) flips and offers centerline symmetry. Blueprints retain the orientation of each part.
- Click × on a squad card to disband it without changing your selection.

## 0.7.0 · 17 декабря 2026

- Пиксельные модули 16×16, отдельные поворотные башни, анимация тяги и повреждений. Синхронизация направления башен в сети.
- Новый лимит площади в 14 / 28 / 56 клеток, обновлённые T2 и T3, две формы брони и цельные детали 2×2 и 3×2. В конструкторе видны модули выбранного класса и младших классов.
- Гатлинг заменяет старую корабельную турель в существующих чертежах. Добавлены пушка, артиллерия, бластер, спаренный бластер и рельсотрон. Обновлены отрисовка флота и обработка столкновений.
- Ships use 16×16 pixel tiles with independent turret heads, animated thrust and damage. Turret angles sync in multiplayer.
- Tiers now allow 14 / 28 / 56 cells. Revised T2 and T3 fleets, two new armor shapes and multi-cell parts. The designer filters parts by tier.
- Existing gun turrets become Gatlings. Added cannons, artillery, blasters, twin blasters and railguns. Optimized fleet rendering and collision resolution.

## 0.6.0 · 15 декабря 2026

- New players start in English. Existing profiles keep Russian. Change the language under **Settings → Language / Язык** in the main menu, then select **Save and back**.
- Players can use different languages in the same room. Built-in designs, notifications and match reports use each player's language. Custom ship names stay unchanged.
- Для новых игроков по умолчанию выбран английский. При обновлении со старым файлом настроек сохранится русский. Сменить язык можно в главном меню через **Настройки → Language / Язык → Сохранить и назад**.
- В одной комнате можно играть на разных языках. Переведены интерфейс, справка, стандартные чертежи, уведомления и статистика. Пользовательские названия кораблей сохраняются.

## 0.5.0 · 15 декабря 2026

Первый выпуск Space Fleet RTS на GitHub для Windows x64.

- После матча можно сравнить всех игроков и ботов на пяти графиках. Доход показывает поступления в секунду, «Заработано» включает сбор обломков. Игровой ВВП складывается из запаса сплава, флота и готовых построек с учётом повреждений. Стартовая база в расчёт не входит.
- Сборщики чинят свои готовые постройки по ПКМ. Shift добавляет цели в очередь. Несколько сборщиков могут работать вместе.
- Ремонтные станции автоматически чинят корабли и постройки в радиусе 350. ПКМ задаёт приоритет. Саму станцию чинит сборщик или соседняя станция. Ремонт расходует сплав и возобновляется через четыре секунды после последнего попадания.
- Хозяин передаёт историю матча при завершении игры. Гость может получить итоги и после автоматического переподключения.
- Версия видна в меню и заголовке окна. Для сетевой игры обновите игру у всех участников, включая выделенный сервер. Настройки и чертежи от Alpha 0.4 сохраняются.
