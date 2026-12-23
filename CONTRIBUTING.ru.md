# Как участвовать в Space Fleet RTS

[English](CONTRIBUTING.md) · [Модели для художников](docs/MODELS.ru.md)

Стабильный код находится в [main](https://github.com/frogorata/space-fleet-rts/tree/main). Новые функции проверяем в [test](https://github.com/frogorata/space-fleet-rts/tree/test). Готовая игра для Windows лежит в [Releases](https://github.com/frogorata/space-fleet-rts/releases). Изменение ветки само по себе не выпускает новую версию.

## Как попробовать test

1. Откройте ветку `test` и выберите **Code → Download ZIP**. Распакуйте исходники в отдельную папку.
2. Установите Godot 4.7.2 **.NET** и .NET SDK 8. Откройте `project.godot` в Godot, дождитесь импорта и выполните `dotnet build` из корня проекта.
3. Нажмите F5 в редакторе. Проверьте номер версии в меню. Для сетевой проверки возьмите один и тот же коммит на обоих компьютерах.

На Windows игра использует общую папку настроек и чертежей `%APPDATA%\Godot\app_userdata\Space Fleet RTS Alpha 0.4`. Для отдельного тестового профиля откройте новое окно PowerShell из корня проекта и запустите игру так, подставив свой путь к Godot.

```powershell
$env:APPDATA = Join-Path $PWD 'TestResults\playtest'
.\Tools\Run.cmd 'C:\Godot\Godot_mono_console.exe'
```

## Как предложить изменение

Прочитайте [раздел 6 лицензии сообщества](LICENSE.ru.md#6-вклад-в-официальный-проект). Вы сохраняете права на работу. В Pull Request подтвердите наличие необходимых прав и согласие на использование принятого вклада в будущих коммерческих версиях. Перед объединением владельцу проекта стоит зафиксировать такое согласие каждого правообладателя.

- Для идеи или ошибки откройте [Issues](https://github.com/frogorata/space-fleet-rts/issues). Укажите версию, карту, шаги, ожидаемый и фактический результат. Для графики приложите скриншот.
- Для собственной правки сделайте [Fork](https://github.com/frogorata/space-fleet-rts/fork) и снимите **Copy the main branch only**, чтобы получить и `test`. В своём форке выберите `test` и создайте от неё ветку, например `art/new-cockpit`.
- Сохраните изменения коммитом в своей ветке и отправьте её в свой форк. В [Pull requests](https://github.com/frogorata/space-fleet-rts/pulls) выберите **New pull request → compare across forks**. Слева укажите `frogorata/space-fleet-rts` и **base: test**, справа свой форк и **compare: art/new-cockpit**. Проверьте список файлов.
- Опишите изменение и проверку. Тексты интерфейса нужны на русском и английском. Приложите только свои материалы или материалы, на использование которых у вас есть права. Личные настройки, ключи, логи и сборки оставьте у себя.

Для распространения отдельного визуального мода достаточно передать его папку. Изменять код игры для этого не нужно.

## Как владельцу принять правку

1. В запросе проверьте, что целевая ветка — `test`. Откройте **Files changed**, посмотрите изменения и протестируйте их. Можно оставить комментарий или попросить исправления.
2. Если всё подходит, объедините запрос с `test`. Код в `main` останется прежним.
3. Когда вся тестовая версия проверена, отдельно сравните [test с main](https://github.com/frogorata/space-fleet-rts/compare/main...test). В этом запросе цель уже `main`. После объединения отдельно подготовьте [релиз](docs/DEVELOPMENT.md).

[Создание форка](https://docs.github.com/en/get-started/exploring-projects-on-github/contributing-to-open-source) · [Запрос из форка](https://docs.github.com/en/pull-requests/collaborating-with-pull-requests/proposing-changes-to-your-work-with-pull-requests/creating-a-pull-request-from-a-fork)
