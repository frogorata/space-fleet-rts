# Space Fleet RTS · 0.9.17

0.9.9 → 0.9.10 → 0.9.11 → 0.9.13 → 0.9.14 → 0.9.15 → 0.9.16 → 0.9.17 → … → 1.0.0

## Дальнейшие планы · идеи

- Проверить экспериментальное меню и читаемость силуэтов кораблей в бою.
- Баланс экономики, оружия и ИИ. Оптимизация крупных боёв.
- Экспериментальный режим для двоих с общей базой и совместным управлением юнитами.
- 1.0.0 — кампания по захвату галактики для одного или двух игроков с исследованиями, открывающими группы модулей. Сюжет обсудим отдельно.

## Future plans · ideas

- Playtest the experimental menu and check ship silhouettes in battle.
- Balance the economy, weapons and AI. Optimize large battles.
- An experimental mode where two players share a base and control the same units.
- 1.0.0 will feature a solo and two-player co-op galactic conquest campaign with research that unlocks groups of modules. Story details are still open.

## Графика · 0.9.17

- Корабли и сооружения используют встроенную графику. Обводка корпуса и брони зависит от соседних блоков. Исправлена тень Сатурна на кольцах.
- Ships and structures use built-in artwork. Hull and armor edges follow neighboring blocks. Saturn now casts a curved shadow on its rings.

## Патруль и сооружения · 0.9.15

- Маршруты патруля, новые модели сооружений, анимация добычи и повышение стоимости шахт.
- Patrol routes, updated structure sprites, animated extraction and higher mine costs.

## Интерфейс · 0.9.14

- Общая тёмная тема и новый конструктор. «Новая игра» откроет кампанию в 1.0.0.
- Unified dark theme and updated ship designer. New game will open the campaign in 1.0.0.

## Эксперимент · 0.9.13

- Пиксельное меню с пустынной планетой, новые штатные корабли и направленные повреждения каркаса.
- Pixel-art menu with a desert planet, revised stock ships and directional frame damage.

## Конструктор · Ship designer

- В 0.9.11 обновлены стыки брони и инструменты конструктора. Несохранённый корабль можно испытать на полигоне.
- Version 0.9.11 updates armor seams and editing tools. Test unsaved designs on the firing range.

## Оружие · Weapon effects

- В 0.9.10 у оружия разные модели снарядов и эффекты попаданий. В песочнице можно измерить DPS на мишени.
- Version 0.9.10 adds distinct projectiles and impacts. A Sandbox target measures actual DPS.

## Карты · реализовано в проекте

- В 0.9.4 добавлено пять секторов с разными схемами точек, охраной, руинами и крупными пиксельными планетами. Описание карт есть в [руководстве](../README.ru.md).

## Maps · implemented in source

- Version 0.9.4 adds five sectors with different node layouts, neutral defenses, wrecks and large pixel art planets. See the [map guide](../README.md).

## Экономика и оборона ИИ · реализовано в проекте

- В «Истощении» ИИ начинает с добычи при наличии свободной руды, улучшает шахты и восстанавливает оборону у штаба и месторождений.

## AI economy and defense · implemented in source

- In Attrition, the AI starts with mining when ore is available, upgrades mines and rebuilds defenses near the HQ and deposits.

## Повреждения · реализовано в проекте

- Корабли и постройки используют единую пиксельную сетку. Разрывы обшивки видны со стороны попадания, ремонт закрывает пробоины.
- В 0.9.5 сильные попадания разрывают рёбра каркаса. Кромки пробоин остывают, а крупные корабли и станции взрываются в несколько этапов.

## Battle damage · implemented in source

- Ships and structures share a pixel scale. Plating tears on the side that took the hit and repairs close the breaches.
- In 0.9.5, heavy hits break exposed ribs. Breach edges cool down, and large ships and stations explode in stages.

## Верфи · реализовано в проекте

- Два лазера собирают корабль по выбранному чертежу. Детали появляются в доке по мере выполнения заказа.
- Модели верфей T2 и T3 увеличены на 20% и 45% соответственно.

## Shipyards · implemented in source

- Twin lasers install modules from the selected blueprint as production progresses.
- T2 and T3 yard models are 20% and 45% larger respectively.
