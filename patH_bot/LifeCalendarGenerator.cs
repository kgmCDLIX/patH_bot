using SixLabors.ImageSharp;
using SixLabors.ImageSharp.PixelFormats;
using SixLabors.ImageSharp.Processing;
using SixLabors.ImageSharp.Drawing.Processing;
using SixLabors.Fonts;

namespace patH_bot;

public static class LifeCalendarGenerator
{
    public static Stream Generate(DateOnly birthDate)
    {
        const int years = 90;
        const int cols = 52;
        const int rows = years;

        const int cellSize = 14;

        const int leftMargin = 50;
        const int rightMargin = 30;
        const int topMargin = 30;
        const int bottomMargin = 30;

        var today = DateOnly.FromDateTime(DateTime.UtcNow);

        if (birthDate > today)
            birthDate = today;

        // Количество полных прожитых лет
        int ageYears = today.Year - birthDate.Year;

        if (birthDate.AddYears(ageYears) > today)
            ageYears--;

        // Дата последнего дня рождения
        var lastBirthday = birthDate.AddYears(ageYears);

        // Количество недель после последнего дня рождения
        int weeksSinceBirthday =
            (today.DayNumber - lastBirthday.DayNumber) / 7;

        int width = cols * cellSize + leftMargin + rightMargin;
        int height = rows * cellSize + topMargin + bottomMargin;

        using var image = new Image<Rgba32>(
            width, height, Color.White
        );

        var font = SystemFonts.CreateFont("Arial", 10);
        var textColor = Color.Black;

        image.Mutate(ctx =>
        {
            var filledColor = Color.IndianRed;
            var emptyBorderColor = Color.DarkGray;

            // Отрисовка клеток календаря
            for (int row = 0; row < rows; row++)
            {
                for (int col = 0; col < cols; col++)
                {
                    int x = leftMargin + col * cellSize;
                    int y = topMargin + row * cellSize;

                    var rect = new Rectangle(
                        x + 1,
                        y + 1,
                        cellSize - 2,
                        cellSize - 2
                    );

                    if (row < ageYears ||
                        (row == ageYears && col < weeksSinceBirthday))
                    {
                        ctx.Fill(filledColor, rect);
                    }
                    else
                    {
                        ctx.Draw(emptyBorderColor, 1, rect);
                    }
                }
            }

            // Подписи возраста
            for (int age = 10; age <= years; age += 10)
            {
                float centerY = topMargin + age * cellSize;

                var ageTextOptions = new RichTextOptions(font)
                {
                    Origin = new PointF(leftMargin - 5, centerY),
                    HorizontalAlignment = HorizontalAlignment.Right,
                    VerticalAlignment = VerticalAlignment.Center
                };

                ctx.DrawText(
                    ageTextOptions,
                    $"{age} лет",
                    textColor
                );
            }

            // Подписи номеров недель
            int[] weekMarks =
            {
                1, 5, 10, 15, 20, 25, 30, 35, 40, 45, 50
            };

            foreach (int w in weekMarks)
            {
                float centerX =
                    leftMargin + (w - 1) * cellSize + cellSize / 2f;

                var weekTextOptions = new RichTextOptions(font)
                {
                    Origin = new PointF(centerX, topMargin - 5),
                    HorizontalAlignment = HorizontalAlignment.Center,
                    VerticalAlignment = VerticalAlignment.Bottom
                };

                ctx.DrawText(
                    weekTextOptions,
                    w.ToString(),
                    textColor
                );
            }
        });

        var ms = new MemoryStream();
        image.SaveAsPng(ms);
        ms.Position = 0;

        return ms;
    }
}