using System.Globalization;
using Telegram.Bot;
using Telegram.Bot.Exceptions;
using Telegram.Bot.Polling;
using Telegram.Bot.Types;
using Telegram.Bot.Types.Enums;
using Telegram.Bot.Types.ReplyMarkups;


namespace patH_bot;

internal class Program
{
    private static async Task Main()
    {

        SQLitePCL.Batteries.Init();

        var token = "---";

        var botClient = new TelegramBotClient(token);
        var cts = new CancellationTokenSource();
        var repo = new UserRepository("bot.db");

        // Запуск фоновой еженедельной рассылки
        _ = Task.Run(async () =>
        {
            while (!cts.IsCancellationRequested)
            {
                try
                {
                    var nowUtc = DateTime.UtcNow;
                    var dueUsers = repo.GetDueUsers(nowUtc, limit: 100);

                    foreach (var u in dueUsers)
                    {
                        if (u.BirthDate is null) continue;

                        using var stream = LifeCalendarGenerator.Generate(u.BirthDate.Value);

                        await botClient.SendPhoto(
                            chatId: u.ChatId,
                            photo: new Telegram.Bot.Types.InputFileStream(stream, "life_calendar.png"),
                            caption: "Еженедельное обновление",
                            replyMarkup: ChangeDateKeyboard(),
                            cancellationToken: cts.Token
                        );

                        repo.BumpNextSend(u.ChatId, GetNextMondayNoonUtc_Moscow(DateTime.UtcNow));
                    }
                }
                catch (Exception ex)
                {
                    Console.WriteLine("Weekly sender error: " + ex);
                }

                await Task.Delay(TimeSpan.FromMinutes(1), cts.Token);
            }
        });

        var receiverOptions = new ReceiverOptions
        {
            AllowedUpdates = new[]
            {
                UpdateType.Message,
                UpdateType.CallbackQuery
            }
        };

        botClient.StartReceiving(
            HandleUpdateAsync,
            HandlePollingErrorAsync,
            receiverOptions,
            cts.Token
        );

        var me = await botClient.GetMe(cts.Token);
        Console.WriteLine($"Бот запущен");
        Console.ReadLine();

        cts.Cancel();


        async Task HandleUpdateAsync(ITelegramBotClient bot, Update update, CancellationToken cancellationToken)
        {
            if (update.Type == UpdateType.CallbackQuery)
            {
                var cq = update.CallbackQuery!;
                var chatId = cq.Message!.Chat.Id;

                repo.GetOrCreate(chatId);

                if (cq.Data == "change_date")
                {
                    repo.SetState(chatId, UserState.WaitingForBirthDate);

                    await bot.AnswerCallbackQuery(cq.Id, cancellationToken: cancellationToken);

                    await bot.SendMessage(
                        chatId: chatId,
                        text: "Ок! Пришли дату рождения в формате *дд.мм.гггг*.\nНапример: `15.03.1998`",
                        parseMode: ParseMode.Markdown,
                        cancellationToken: cancellationToken
                    );
                }

                return;
            }

            if (update.Type != UpdateType.Message)
                return;

            var msg = update.Message!;
            if (string.IsNullOrWhiteSpace(msg.Text))
                return;

            var chatIdMsg = msg.Chat.Id;
            var text = msg.Text.Trim();

            var user = repo.GetOrCreate(chatIdMsg);

            if (text.StartsWith("/start", StringComparison.OrdinalIgnoreCase))
            {
                // если даты ещё нет — просим
                if (user.BirthDate is null)
                {
                    repo.SetState(chatIdMsg, UserState.WaitingForBirthDate);

                    await bot.SendMessage(
                        chatId: chatIdMsg,
                        text: "Привет! Отправь дату рождения в формате *дд.мм.гггг* (например, `15.03.1998`).\n" +
                              "Я запомню её и буду присылать новую табличку каждый понедельник в 12:00 (МСК).",
                        parseMode: ParseMode.Markdown,
                        cancellationToken: cancellationToken
                    );
                }
                else
                {
                    await bot.SendMessage(
                        chatId: chatIdMsg,
                        text: "Дата уже сохранена. Если нужно - поменяй её кнопкой ниже.",
                        replyMarkup: ChangeDateKeyboard(),
                        cancellationToken: cancellationToken
                    );
                }

                return;
            }

            if (text.StartsWith("/life", StringComparison.OrdinalIgnoreCase))
            {
                // ввести/изменить дату
                repo.SetState(chatIdMsg, UserState.WaitingForBirthDate);

                await bot.SendMessage(
                    chatId: chatIdMsg,
                    text: "Пришли дату рождения в формате *дд.мм.гггг*.\nНапример: `15.03.1998`",
                    parseMode: ParseMode.Markdown,
                    cancellationToken: cancellationToken
                );
                return;
            }

            // Если ждём дату — парсим
            if (user.State == UserState.WaitingForBirthDate)
            {
                if (TryParseBirthDate(text, out var birthDate))
                {
                    using var stream = LifeCalendarGenerator.Generate(birthDate);

                    await bot.SendPhoto(
                        chatId: chatIdMsg,
                        photo: new Telegram.Bot.Types.InputFileStream(stream, "life_calendar.png"),
                        caption: "Вот твоя жизнь в неделях:",
                        replyMarkup: ChangeDateKeyboard(),
                        cancellationToken: cancellationToken
                    );

                    repo.SaveBirthDateAndSchedule(chatIdMsg, birthDate, GetNextMondayNoonUtc_Moscow(DateTime.UtcNow));
                    return;
                }

                await bot.SendMessage(
                    chatId: chatIdMsg,
                    text: "Не понял дату. Нужен формат *дд.мм.гггг*, например `15.03.1998`.",
                    parseMode: ParseMode.Markdown,
                    cancellationToken: cancellationToken
                );
                return;
            }

            // обычный ответ
            await bot.SendMessage(
                chatId: chatIdMsg,
                text: "Нажми «Изменить дату» или отправь /life.",
                replyMarkup: ChangeDateKeyboard(),
                cancellationToken: cancellationToken
            );
        }

        Task HandlePollingErrorAsync(ITelegramBotClient bot, Exception exception, CancellationToken cancellationToken)
        {
            var errorMessage = exception switch
            {
                ApiRequestException apiRequestException
                    => $"Telegram API Error:\n[{apiRequestException.ErrorCode}]\n{apiRequestException.Message}",
                _ => exception.ToString()
            };

            Console.WriteLine(errorMessage);
            return Task.CompletedTask;
        }
    }

    private static InlineKeyboardMarkup ChangeDateKeyboard() =>
        new InlineKeyboardMarkup(InlineKeyboardButton.WithCallbackData("Изменить дату", "change_date"));

    private static bool TryParseBirthDate(string text, out DateOnly birthDate)
    {
        // Основной: dd.MM.yyyy
        if (DateOnly.TryParseExact(
                text,
                "dd.MM.yyyy",
                CultureInfo.GetCultureInfo("ru-RU"),
                DateTimeStyles.None,
                out birthDate))
            return true;

        birthDate = default;
        return false;
    }

    private static DateTime GetNextMondayNoonUtc_Moscow(DateTime nowUtc)
    {
        TimeZoneInfo tz;
        try { tz = TimeZoneInfo.FindSystemTimeZoneById("Europe/Moscow"); }
        catch { tz = TimeZoneInfo.FindSystemTimeZoneById("Russian Standard Time"); }

        var nowLocal = TimeZoneInfo.ConvertTimeFromUtc(nowUtc, tz);

        int daysUntilMonday = ((int)DayOfWeek.Monday - (int)nowLocal.DayOfWeek + 7) % 7;

        var targetLocal = new DateTime(
            nowLocal.Year, nowLocal.Month, nowLocal.Day,
            12, 0, 0,
            DateTimeKind.Unspecified
        ).AddDays(daysUntilMonday);
        
        if (daysUntilMonday == 0 && nowLocal.TimeOfDay >= new TimeSpan(12, 0, 0))
            targetLocal = targetLocal.AddDays(7);

        return DateTime.SpecifyKind(TimeZoneInfo.ConvertTimeToUtc(targetLocal, tz), DateTimeKind.Utc);
    }
}
