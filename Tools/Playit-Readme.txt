SPACE FLEET RTS   /   Windows x64   /   Multiplayer

ENGLISH

Check the version in the main menu. Everyone needs the same version.
Select Play → Multiplayer. Guests only need the game.

GUEST
Open Join by code. Paste the full invitation, including the address, port and
code after #. Click Join. Once connected, the game remembers the address.
Next time, Code only works if the server address and port stay the same.

HOST
1. Link the Playit Windows agent to your account at https://playit.gg/download/windows
2. Set up one UDP tunnel to 127.0.0.1 on local port 24731. Use Global
   and leave Proxy Protocol off. Keep the agent running.
3. Choose Host via Playit. Enter the public domain and external port given
   by Playit (domain:port) and click Create room.
4. Click Copy for internet. Send the invitation privately to your friends.
   Never share the Playit agent claim link. Keep the game open.
5. Assign teams and leave open slots for guests. Click Start match when ready.

On the same LAN, use Create room and copy the LAN invitation instead.
If disconnected, stay in the game for up to two minutes to reconnect.
Only run Start-Server.cmd if using a separate dedicated server process.
https://github.com/frogorata/space-fleet-rts/blob/main/docs/MULTIPLAYER.en.md

РУССКИЙ

Распакуйте архив целиком. Запускайте SpaceFleetRTS.exe рядом с папкой
data_SpaceFleetRTS_windows_x86_64. Используйте одинаковую версию игры.

ДЛЯ ИГРЫ ВДВОЁМ ЧЕРЕЗ PLAYIT

1. Хозяин запускает агент с https://playit.gg/download/windows и привязывает
   его к своему аккаунту. Гостю достаточно игры.
2. В панели Playit добавьте обычный туннель UDP на один порт. Выберите Global,
   Local Address 127.0.0.1, Local Port 24731. Оставьте Proxy Protocol выключенным.
   Скопируйте публичное имя с внешним портом. Порт назначает Playit.
3. В игре хозяин выбирает «Играть» → «Мультиплеер» → «Создать через Playit».
   Вставьте публичный адрес с портом. Нажмите «Создать комнату».
   Игра запускает сервер сама. Отдельно запускать Start-Server.cmd не нужно.
4. Нажмите «Копировать для интернета» и отправьте приглашение другу лично.
   Гость выбирает «Войти по коду» и вставляет всю строку с адресом и кодом.
5. После успешного входа игра запомнит адрес. Пока он остаётся прежним,
   для следующих матчей достаточно кнопки «Только код» и восьми символов.

Не закрывайте игру хозяина и агент до конца матча. При обрыве связи у гостя
оставьте игру открытой. Клиент пробует восстановить связь до двух минут.
Приглашение содержит адрес туннеля. Для входа в комнату нужен код.
Никому не передавайте ссылку для привязки агента и ключи своего аккаунта.

ЕСЛИ ИГРА ЗАМИРАЕТ

Сверьте номер версии в главном меню у всех игроков. Во время матча
рядом с FPS отображается пинг в мс. У хозяина это максимальный пинг гостей.
«Пауза сети» показывает, сколько секунд нет новых данных о мире.
При повторном обрыве запомните время на таймере матча. После выхода из игры
сохраните строки NET из файла на обоих ПК до следующего запуска игры.
%APPDATA%\Godot\app_userdata\Space Fleet RTS Alpha 0.4\logs\godot.log

ЕСЛИ СЕРВЕР НЕ ОТВЕЧАЕТ

Проверьте, что агент онлайн и указан UDP. На вашем ПК всегда используется
порт 24731. В приглашении должен быть внешний порт из панели Playit.
Если вы сменили туннель, отправьте новое приглашение целиком.
Если оба ПК в одной локальной сети, доступна обычная кнопка «Создать комнату».

ОТДЕЛЬНЫЙ СЕРВЕР НА ПК ХОЗЯИНА

Это второй способ. Одновременно запускать оба способа на одном порту нельзя.
Запустите Start-Server.cmd и оставьте окно открытым. Затем в SpaceFleetRTS.exe
выберите «Создать на выделенном сервере» и введите 127.0.0.1:24731.
Для первого входа гость в «Войти по коду» → «Настройки сервера» указывает
публичный адрес Playit с внешним портом и вводит код комнаты отдельно.
Следующий вход с тем же адресом возможен по короткому коду.
Сервер обслуживает одну комнату. После остановки сервера матч теряется.
Закройте окно сервера и остановите туннель после игры.
