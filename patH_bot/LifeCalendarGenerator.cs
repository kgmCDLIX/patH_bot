using System;
using System.Globalization;
using System.IO;
using SixLabors.ImageSharp;
using SixLabors.ImageSharp.PixelFormats;
using SixLabors.ImageSharp.Processing;
using SixLabors.ImageSharp.Drawing.Processing;
using SixLabors.Fonts;


namespace patH_bot
{
    public class LifeCalendarGenerator
    {
        public static Stream Generate(DateOnly birthDate)
        {
            const int years = 90;
            const int cols = 52;
            const int rows = years;


            const int cellSize = 14; // сторона квадрата

            const int leftMargin = 50;
            const int rightMargin = 30;
            const int topMargin = 30;
            const int bottomMargin = 30;

            var today = DateOnly.FromDateTime(DateTime.UtcNow);

            if (birthDate > today)
            {
                birthDate = today;
            }

            var birthDateTime = birthDate.ToDateTime(TimeOnly.MinValue);
            var todayDateTime = today.ToDateTime(TimeOnly.MinValue);
            int ageWeeks = (int)((todayDateTime - birthDateTime).TotalDays / 7.0);

            int maxWeeks = rows * cols;
            if (ageWeeks > maxWeeks)
            {
                ageWeeks = maxWeeks;
            }

            int width = cols * cellSize + leftMargin + rightMargin;
            int height = rows * cellSize + topMargin + bottomMargin;

            var image = new Image<Rgba32>(width, height, Color.White);

            var font = SystemFonts.CreateFont("Arial", 10);
            var textColor = Color.Black;

            image.Mutate(ctx =>
            {
                ctx.Fill(Color.White);

                var filledColor = Color.IndianRed;
                var emptyBorderColor = Color.DarkGray;

                int weekIndex = 0;

                for (int row = 0; row < rows; row++)
                {
                    for (int col = 0; col < cols; col++)
                    {
                        int x = leftMargin + col * cellSize;
                        int y = topMargin + row * cellSize;

                        // отступ внутпри клетки, для границ

                        var rect = new Rectangle(x + 1, y + 1, cellSize - 2, cellSize - 2);

                        if (weekIndex < ageWeeks)
                        {
                            ctx.Fill(filledColor, rect); // прошедшая неделя
                        }
                        else
                        {
                            ctx.Draw(emptyBorderColor, 1, rect); // будущая 
                        }

                        weekIndex++;
                    }
                }

                for (int age = 10; age <= years; age += 10)
                {
                    int rowIndex = age - 1;

                    if (rowIndex < 0 || rowIndex >= rows)
                        continue;

                    float centerY = topMargin + rowIndex * cellSize + cellSize / 2f;

                    var ageTextOptions = new RichTextOptions(font)
                    {
                        Origin = new PointF(leftMargin - 5, centerY),
                        HorizontalAlignment = HorizontalAlignment.Right,
                        VerticalAlignment = VerticalAlignment.Center
                    };

                    ctx.DrawText(ageTextOptions, $"{age} лет", textColor);
                }

                int[] weekMarks = { 1, 5, 10, 15, 20, 25, 30, 35, 40, 45, 50 };

                foreach (int w in weekMarks) {
                    if (w < 1 || w > cols) continue;

                    int colIndex = w - 1;
                    float centerX = leftMargin + colIndex * cellSize + cellSize / 2f;
                    float baseLineY = topMargin - 5;

                    var weekTextOptions = new RichTextOptions(font)
                    {
                        Origin = new PointF(centerX, baseLineY),
                        HorizontalAlignment = HorizontalAlignment.Center,
                        VerticalAlignment = VerticalAlignment.Bottom
                    };

                    ctx.DrawText(weekTextOptions, w.ToString(), textColor);
                }

            });

            var ms = new MemoryStream();
            image.SaveAsPng(ms);
            ms.Position = 0;
            return ms;
        }
    }
}
