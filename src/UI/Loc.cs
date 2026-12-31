using System;
using System.Collections.Generic;

namespace CoopTool
{
    enum Phrase
    {
        PlayerNumber,
        You,
        Chat,
        Duel,
        Send,
        Cancel,
        Accept,
        Decline,
        Waiting,
        RushQuestion,
        DuelQuestion,
        SkipQuestion,
        SoloTimes,
        CoopTimes,
        Disconnected,
        DisconnectedOutside,
        HostNotFound,
        Joining,
        Joined,
        HasJoined,
        HasLeft,
        WrongPlace,
        Hosting,
        SteamHosting,
        LoadFailed,
        CouldNotHost,
        CouldNotJoin,
        NotAnAddress,
        LostPlayer,
        HostFull,
        NoArabic,
        DuelsInTraining,
        DuelNoAnswer,
        YouWon,
        DuelDraw,
        YouLost,
        DuelOver,
        DuelCancelled,
        DuelStarted,
        DuelCharacterChanged,
        DuelLocked,
        SkipDeclined,
        SkipNoAnswer,
        ReenterRoom,
        RushCancelled,
        CouldNotStart,
        Declined,
        GoToRushRoom,
        NoAnswer,
        RecordsRejected,
        TimeNotRecorded,
        SteamHostingPublic,
        MenuTitle,
        Private,
        Public,
        On,
        Off,
        MenuCoop,
        MenuPlayers,
        MenuNickname,
        MenuVisibility,
        MenuTranslate,
        MenuLanguage,
        MenuOriginal,
        MenuDistance,
        MenuConnection,
        MenuPort,
        MenuAddress,
        MenuHitLog,
        MenuTransparency,
        HelpNickname,
        HelpVisibility,
        HelpTranslate,
        HelpReconnect,
        MenuKeys,
    }

    static class Loc
    {
        // The game's language. Session keeps it up to date.
        internal static string Language = "English";

        // Columns: English, Russian, Arabic (all three complete), then the few prompts that also exist in
        // Korean, Japanese, Chinese and Thai. A missing entry is shown in English.
        static readonly string[] others = { "Korean", "Japanese", "Chinese", "Thai" };

        internal static readonly Dictionary<Phrase, string[]> Table = new()
        {
            [Phrase.PlayerNumber] = new[] { "Player {0}", "Игрок {0}", "اللاعب {0}" },
            [Phrase.You] = new[] { "You: {0}", "Вы: {0}", "أنت: {0}" },
            [Phrase.Chat] = new[] { "Chat", "Чат", "الدردشة", "채팅", "チャット", "聊天", "แชท" },
            [Phrase.Duel] = new[] { "Duel", "Дуэль", "مبارزة", "결투", "決闘", "决斗" },
            [Phrase.Send] = new[] { "Send", "Отправить", "إرسال", "보내기", "送信", "发送" },
            [Phrase.Cancel] = new[] { "Cancel", "Отмена", "إلغاء", "취소", "キャンセル", "取消" },
            [Phrase.Accept] = new[] { "Accept", "Принять", "قبول", "수락", "参加", "接受" },
            [Phrase.Decline] = new[] { "Decline", "Отклонить", "رفض", "거절", "断る", "拒绝" },
            [Phrase.Waiting] = new[] { "Waiting for the others...", "Ждём игроков...", "في انتظار الآخرين...", "다른 플레이어를 기다리는 중...", "他のプレイヤーを待っています...", "等待其他玩家..." },
            [Phrase.RushQuestion] = new[] { "Boss rush?", "Босс-раш?", "اندفاع الزعماء؟", "보스 러시?", "ボスラッシュ？", "Boss Rush？" },
            [Phrase.DuelQuestion] = new[] { "Duel?", "Дуэль?", "مبارزة؟", "결투?", "決闘？", "决斗？" },
            [Phrase.SkipQuestion] = new[] { "Skip cutscene?", "Пропустить сцену?", "تخطي المشهد؟", "컷신을 건너뛸까요?", "ムービーをスキップ？", "跳过过场动画？" },
            [Phrase.SoloTimes] = new[] { "Solo times", "Соло-рекорды", "أوقات اللعب الفردي", "솔로 기록", "ソロ記録", "单人记录" },
            [Phrase.CoopTimes] = new[] { "Co-op times", "Кооп-рекорды", "أوقات اللعب التعاوني", "협동 기록", "協力記録", "合作记录" },
            [Phrase.Disconnected] = new[] { "Disconnected", "Отключено", "تم قطع الاتصال" },
            [Phrase.DisconnectedOutside] = new[] { "Disconnected: not in boss rush or training", "Отключено: вы не в босс-раше и не на тренировке", "تم قطع الاتصال: لست في اندفاع الزعماء أو التدريب" },
            [Phrase.HostNotFound] = new[] { "Host not found. Press F7 to try again", "Хост не найден. Нажмите F7, чтобы повторить", "لم يتم العثور على المضيف. اضغط F7 للمحاولة مجددًا" },
            [Phrase.Joining] = new[] { "Joining{0}", "Подключение{0}", "جارٍ الانضمام{0}" },
            [Phrase.Joined] = new[] { "Joined", "Подключено", "تم الانضمام" },
            [Phrase.HasJoined] = new[] { "{0} has joined", "{0} теперь в игре", "انضم {0}" },
            [Phrase.HasLeft] = new[] { "{0} disconnected", "{0} больше не в игре", "انقطع اتصال {0}" },
            [Phrase.WrongPlace] = new[] { "Use this in boss rush, training or a menu", "Доступно в босс-раше, на тренировке и в меню", "هذا متاح في اندفاع الزعماء أو التدريب أو القوائم" },
            [Phrase.Hosting] = new[] { "Hosting{0}", "Вы хост{0}", "أنت المضيف{0}" },
            [Phrase.LoadFailed] = new[] { "CoopTool failed to load: {0}. See the log.", "CoopTool не загрузил: {0}. Подробности в логе.", "تعذر على CoopTool تحميل: {0}. راجع السجل." },
            [Phrase.SteamHosting] = new[] { "Steam friends can press F7\nSteam ID: {0}", "Друзья в Steam могут нажать F7\nSteam ID: {0}", "يمكن لأصدقائك على Steam الضغط على F7\nSteam ID: {0}" },
            [Phrase.CouldNotHost] = new[] { "Could not host. Is another copy already hosting?", "Не удалось создать игру. Возможно, другая копия уже хост?", "تعذرت الاستضافة. هل توجد نسخة أخرى تستضيف بالفعل؟" },
            [Phrase.CouldNotJoin] = new[] { "Could not join: see the log", "Не удалось подключиться: см. лог", "تعذر الانضمام: راجع السجل" },
            [Phrase.NotAnAddress] = new[] { "Not an address: {0}", "Это не адрес: {0}", "هذا ليس عنوانًا: {0}" },
            [Phrase.LostPlayer] = new[] { "Lost P{0}: nothing heard for {1} s.", "Связь с P{0} потеряна: нет ответа {1} с.", "فُقد الاتصال مع P{0}: لا رد منذ {1} ثانية." },
            [Phrase.HostFull] = new[] { "The host at {0} is full ({1} players).", "У хоста {0} нет мест (игроков: {1}).", "المضيف {0} ممتلئ (عدد اللاعبين: {1})." },
            [Phrase.NoArabic] = new[] { "Arabic needs the DSTranslator mod. Translating into English.", "Для арабского нужен мод DSTranslator. Перевод на английский.", "العربية تحتاج إلى إضافة DSTranslator. ستتم الترجمة إلى الإنجليزية." },
            [Phrase.DuelsInTraining] = new[] { "Duels are in the training room", "Дуэли проводятся в тренировочной комнате", "المبارزات متاحة في غرفة التدريب" },
            [Phrase.DuelNoAnswer] = new[] { "No answer to the duel", "На вызов на дуэль не ответили", "لم يرد أحد على طلب المبارزة" },
            [Phrase.YouWon] = new[] { "You defeated {0}", "Вы победили: {0}", "لقد هزمت {0}" },
            [Phrase.DuelDraw] = new[] { "Time is up: a draw", "Время вышло: ничья", "انتهى الوقت: تعادل" },
            [Phrase.YouLost] = new[] { "You were defeated", "Вы проиграли", "لقد هُزمت" },
            [Phrase.DuelOver] = new[] { "The duel is over", "Дуэль окончена", "انتهت المبارزة" },
            [Phrase.DuelCancelled] = new[] { "Duel cancelled", "Дуэль отменена", "أُلغيت المبارزة" },
            [Phrase.DuelStarted] = new[] { "Duel with {0}", "Дуэль с {0}", "مبارزة مع {0}" },
            [Phrase.DuelCharacterChanged] = new[] { "Duel ended: the character changed", "Дуэль окончена: персонаж сменился", "انتهت المبارزة: تغيرت الشخصية" },
            [Phrase.DuelLocked] = new[] { "Locked during a duel", "Недоступно во время дуэли", "مقفل أثناء المبارزة" },
            [Phrase.SkipDeclined] = new[] { "{0} declined the skip", "{0}: отказ пропускать сцену", "رفض {0} التخطي" },
            [Phrase.SkipNoAnswer] = new[] { "No answer to the skip", "Нет ответа на пропуск сцены", "لا رد على طلب التخطي" },
            [Phrase.ReenterRoom] = new[] { "Re-enter the room and try again", "Зайдите в комнату заново и повторите", "ادخل الغرفة مجددًا وحاول مرة أخرى" },
            [Phrase.RushCancelled] = new[] { "Boss rush cancelled", "Босс-раш отменён", "أُلغي اندفاع الزعماء" },
            [Phrase.CouldNotStart] = new[] { "Could not start: see the log", "Не удалось начать: см. лог", "تعذر البدء: راجع السجل" },
            [Phrase.Declined] = new[] { "{0} declined", "{0}: отказ", "رفض {0}" },
            [Phrase.GoToRushRoom] = new[] { "Go to the boss rush room, then press Y", "Перейдите в комнату босс-раша и нажмите Y", "اذهب إلى غرفة اندفاع الزعماء ثم اضغط Y" },
            [Phrase.NoAnswer] = new[] { "No answer", "Нет ответа", "لا يوجد رد" },
            [Phrase.RecordsRejected] = new[] { "Co-op records were changed or damaged and were rejected", "Кооп-рекорды изменены или повреждены и отклонены", "تم رفض أرقام اللعب التعاوني لأنها معدلة أو تالفة" },
            [Phrase.TimeNotRecorded] = new[] { "Time not recorded: the game's speed was altered", "Время не записано: скорость игры была изменена", "لم يُسجل الوقت: تم التلاعب بسرعة اللعبة" },
            [Phrase.SteamHostingPublic] = new[] { "PUBLIC: anyone with your Steam ID can join\nSteam ID: {0}", "ПУБЛИЧНАЯ: войти может любой, у кого есть ваш Steam ID\nSteam ID: {0}", "غرفة عامة: يمكن لأي شخص لديه Steam ID الخاص بك الانضمام\nSteam ID: {0}" },
            [Phrase.MenuTitle] = new[] { "Settings", "Настройки", "الإعدادات" },
            [Phrase.Private] = new[] { "Private", "Приватно", "خاص" },
            [Phrase.Public] = new[] { "Public", "Публично", "عام" },
            [Phrase.On] = new[] { "On", "Вкл.", "تشغيل" },
            [Phrase.Off] = new[] { "Off", "Выкл.", "إيقاف" },
            [Phrase.MenuCoop] = new[] { "Co-op", "Кооператив", "اللعب التعاوني" },
            [Phrase.MenuPlayers] = new[] { "Other players", "Другие игроки", "اللاعبون الآخرون" },
            [Phrase.MenuNickname] = new[] { "Nickname", "Никнейм", "اللقب" },
            [Phrase.MenuVisibility] = new[] { "Visibility", "Видимость", "الظهور" },
            [Phrase.MenuTranslate] = new[] { "Translate chat", "Перевод чата", "ترجمة الدردشة" },
            [Phrase.MenuLanguage] = new[] { "Translate into", "Переводить на", "الترجمة إلى" },
            [Phrase.MenuOriginal] = new[] { "Show original text", "Показывать оригинал", "عرض النص الأصلي" },
            [Phrase.MenuDistance] = new[] { "Duel distance", "Дистанция дуэли", "مسافة المبارزة" },
            [Phrase.MenuConnection] = new[] { "Connection", "Соединение", "الاتصال" },
            [Phrase.MenuPort] = new[] { "Port", "Порт", "المنفذ" },
            [Phrase.MenuAddress] = new[] { "Host address", "Адрес хоста", "عنوان المضيف" },
            [Phrase.MenuHitLog] = new[] { "Hit log", "Лог попаданий", "سجل الإصابات" },
            [Phrase.MenuTransparency] = new[] { "Player transparency", "Прозрачность игроков", "شفافية اللاعبين" },
            [Phrase.HelpNickname] = new[] { "Empty: Player N. A name from -coopnick is fixed.", "Пусто: Игрок N. Имя из -coopnick не меняется.", "فارغ: اللاعب N. اسم -coopnick ثابت." },
            [Phrase.HelpVisibility] = new[] { "Public lets non-friends join by Steam ID.", "Публично: не друзья входят по Steam ID.", "عام: ينضم غير الأصدقاء عبر Steam ID." },
            [Phrase.HelpTranslate] = new[] { "Translation sends other players' messages to Google.", "Перевод отправляет чужие сообщения в Google.", "الترجمة ترسل رسائل الآخرين إلى Google." },
            [Phrase.HelpReconnect] = new[] { "Applied when the menu closes; this may reconnect.", "Применяется при закрытии меню; возможно переподключение.", "يُطبَّق عند إغلاق القائمة، وقد يُعاد الاتصال." },
            [Phrase.MenuKeys] = new[] { "Click or arrows and Enter. F8 or Esc: close.", "Мышь или стрелки и Enter. F8 или Esc: закрыть.", "انقر أو استخدم الأسهم و Enter. F8 أو Esc: إغلاق." },
        };

        // What the game's language drop-down is set to, as a name Column knows. The game has neither
        // Russian nor Arabic: DSTranslator adds them, named after their folders.
        internal static string Resolve(string code, string name, bool translator)
        {
            code ??= "";
            name = (name ?? "").Trim();
            if (code.StartsWith("ru", StringComparison.OrdinalIgnoreCase)) return "Russian";
            bool arabic = code.StartsWith("ar", StringComparison.OrdinalIgnoreCase) ||
                name.StartsWith("Arabic", StringComparison.OrdinalIgnoreCase) || name.Contains("عرب");
            // Without DSTranslator the letters would be unjoined and in the wrong order.
            return !arabic ? name : translator ? "Arabic" : "English";
        }

        internal static int Column(string language)
        {
            language = (language ?? "").Trim();
            // "Русский" is the name DSTranslator adds to the game's language menu.
            if (language.StartsWith("Russian", StringComparison.OrdinalIgnoreCase) ||
                language.StartsWith("Русский", StringComparison.OrdinalIgnoreCase)) return 1;
            if (language == "Arabic") return 2;
            for (int i = 0; i < others.Length; i++)
                if (language.StartsWith(others[i], StringComparison.OrdinalIgnoreCase)) return i + 3;
            return 0;
        }

        internal static string T(Phrase phrase, params object[] args) => In(Language, phrase, args);

        internal static string In(string language, Phrase phrase, params object[] args)
        {
            var words = Table[phrase];
            int column = Column(language);
            var text = words[column < words.Length ? column : 0];
            return args.Length == 0 ? text : string.Format(text, args);
        }
    }
}
