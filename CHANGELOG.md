# История версий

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
