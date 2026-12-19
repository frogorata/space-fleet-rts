# Space Fleet RTS · 0.9.9

0.9.5 → 0.9.6 → 0.9.7 → 0.9.8 → 0.9.9 → 1.0.0

## Дальнейшие планы · идеи

- Разные модели снарядов и доработка стыков корабельных модулей, особенно брони.
- Экспериментальный режим для двоих с общей базой и совместным управлением юнитами.
- После доработки основных механик — кампания по захвату галактики для одного или двух игроков с исследованиями, открывающими группы модулей. Сюжет обсудим отдельно.

## Future plans · ideas

- Distinct projectile models and better connections between ship modules, especially armor.
- An experimental mode where two players share a base and control the same units.
- Once the core mechanics are polished, a solo and two-player co-op galactic conquest campaign with research that unlocks groups of modules. Story details are still open.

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
