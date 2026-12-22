using System;
using System.IO;
using System.Security.Cryptography.X509Certificates;
using NAudio.Wave;
using Vosk;
using System.Diagnostics;
using System.Threading.Tasks;

class Program
{
    private static VoskRecognizer recognizer;

    
    static void Main(string[] args)
    {
        
        string modelPath = @".\vosk-model-small-ru-0.22";

        Vosk.Vosk.SetLogLevel(-1);

        if (!Directory.Exists(modelPath))
        {
            Console.ForegroundColor = ConsoleColor.Red;
            Console.WriteLine($"[ОШИБКА]: Папка с моделью не найдена по пути: {modelPath}");
            Console.WriteLine("Пожалуйста, скопируйте распакованную модель в папку рядом с исполняемым файлом.");
            Console.ResetColor();
            Console.ReadLine();
            return;
        }

        Console.WriteLine("Загрузка языковой модели Vosk... Пожалуйста, подождите.");

        using (Model model = new Model(modelPath))
        {
            recognizer = new VoskRecognizer(model, 16000.0f);

            using (var waveIn = new WaveInEvent())
            {
                waveIn.WaveFormat = new WaveFormat(16000, 16, 1);
                waveIn.DataAvailable += WaveIn_DataAvailable;

                try
                {
                    waveIn.StartRecording();

                    Console.Clear();
                    Console.ForegroundColor = ConsoleColor.Green;
                    Console.WriteLine("=== РАСПОЗНАВАНИЕ РЕЧИ ЗАПУЩЕНО ===");
                    Console.ResetColor();
                    Console.WriteLine("Микрофон готов к работе. Говорите...");
                    Console.WriteLine("Для выхода из программы нажмите [Enter].\n");

                    Console.ReadLine();

                    waveIn.StopRecording();
                }
                catch (Exception ex)
                {
                    Console.ForegroundColor = ConsoleColor.Red;
                    Console.WriteLine($"Ошибка запуска микрофона: {ex.Message}");
                    Console.ResetColor();
                    Console.ReadLine();
                }
            }

            PrintFinalRemainingText();
        }
    }

    private static void WaveIn_DataAvailable(object sender, WaveInEventArgs e)
    {
        if (e.BytesRecorded == 0 || e.Buffer == null) return;

        if (recognizer.AcceptWaveform(e.Buffer, e.BytesRecorded))
        {
            string jsonResult = recognizer.Result();
            string cleanText = ExtractValueFromJsonString(jsonResult, "text").Trim().ToLower();

            if (!string.IsNullOrWhiteSpace(cleanText))
            {
                ClearCurrentConsoleLine();
                Console.ForegroundColor = ConsoleColor.Cyan;
                Console.WriteLine($"[Текст]: {cleanText}");
                Console.ResetColor();
                CommandManager(cleanText);
            }
        }
        else
        {
            string jsonPartial = recognizer.PartialResult();
            string partialText = ExtractValueFromJsonString(jsonPartial, "partial");

            if (!string.IsNullOrWhiteSpace(partialText))
            {
                Console.Write($"\r[Слушаю...]: {partialText}");
            }
        }
    }

    public static int GetLevenshteinDistance(string source, string target)
    {
        if (string.IsNullOrEmpty(source))
            return string.IsNullOrEmpty(target) ? 0 : target.Length;

        if (string.IsNullOrEmpty(target))
            return source.Length;

        int sourceLength = source.Length;
        int targetLength = target.Length;

        int[,] distance = new int[sourceLength + 1, targetLength + 1];

        for (int i = 0; i <= sourceLength; distance[i, 0] = i++) { }
        for (int j = 0; j <= targetLength; distance[0, j] = j++) { }

        for (int i = 1; i <= sourceLength; i++)
        {
            for (int j = 1; j <= targetLength; j++)
            {
                int cost = (target[j - 1] == source[i - 1]) ? 0 : 1;

                distance[i, j] = Math.Min(
                    Math.Min(distance[i - 1, j] + 1, distance[i, j - 1] + 1),
                    distance[i - 1, j - 1] + cost
                );
            }
        }

        return distance[sourceLength, targetLength];
    }

    private static string ExtractValueFromJsonString(string json, string key)
    {
        try
        {
            string searchKey = "\"" + key + "\" : \"";
            int startIndex = json.IndexOf(searchKey);
            if (startIndex == -1) return string.Empty;

            startIndex += searchKey.Length;
            int endIndex = json.IndexOf("\"", startIndex);
            if (endIndex == -1) return string.Empty;

            return json.Substring(startIndex, endIndex - startIndex);
        }
        catch
        {
            return string.Empty;
        }
    }

    private static void ClearCurrentConsoleLine()
    {
        int currentLineCursor = Console.CursorTop;
        Console.SetCursorPosition(0, currentLineCursor);
        Console.Write(new string(' ', Console.WindowWidth));
        Console.SetCursorPosition(0, currentLineCursor);
    }

    private static void PrintFinalRemainingText()
    {
        string finalJson = recognizer.FinalResult();
        string finalContext = ExtractValueFromJsonString(finalJson, "text");
        if (!string.IsNullOrWhiteSpace(finalContext))
        {
            Console.ForegroundColor = ConsoleColor.Cyan;
            Console.WriteLine($"\n[Текст]: {finalContext}");
            Console.ResetColor();
        }
    }
    static bool isActivated = false;
    static DateTime lastActionTime;
    static void CommandManager(string text)
    {
        // 1. Предварительная очистка текста
        string cleanedText = text.ToLower().Trim();

        // Заменяем все знаки препинания на пробелы, чтобы они не прилипали к словам
        cleanedText = cleanedText.Replace(",", " ").Replace(".", " ").Replace("!", " ").Replace("?", " ");

        // Убираем двойные пробелы, если они есть
        while (cleanedText.Contains("  "))
        {
            cleanedText = cleanedText.Replace("  ", " ");
        }

        // Разделяем на слова для проверки активации
        string[] words = cleanedText.Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries);
        if (words.Length == 0) return;

        // 2. ПРОВЕРКА ТАЙМАУТА (10 секунд)
        if (isActivated && lastActionTime != DateTime.MinValue)
        {
            if ((DateTime.Now - lastActionTime).TotalSeconds > 10)
            {
                isActivated = false;
                Console.WriteLine("Маша: 'Время ожидания истекло. До связи!'");
            }
        }

        // 3. БЛОК АКТИВАЦИИ
        if (!isActivated)
        {
            bool nameFound = false;
            foreach (string word in words)
            {
                if (GetLevenshteinDistance(word, "маша") <= 2)
                {
                    nameFound = true;
                    break;
                }
            }

            if (nameFound)
            {
                isActivated = true;
                lastActionTime = DateTime.Now;
                Console.WriteLine("Маша активирована! Слушаю команду (у вас есть 10 секунд)...");
            }
        }

        // 4. БЛОК КОМАНД
        if (isActivated)
        {
            bool commandRecognized = false;

            // Ищем ключевые слова во всем тексте с запасом на опечатки
            bool hasVkluchi = false;
            bool hasYandex = false;
            bool hasPochta = false;

            foreach (string word in words)
            {
                if (GetLevenshteinDistance(word, "включи") <= 2 || GetLevenshteinDistance(word, "открой") <= 2) hasVkluchi = true;
                if (GetLevenshteinDistance(word, "яндекс") <= 2) hasYandex = true;
                if (GetLevenshteinDistance(word, "почту") <= 2 || GetLevenshteinDistance(word, "почта") <= 2) hasPochta = true;
            }

            // Проверяем комбинации ключевых слов
            if (hasVkluchi && hasYandex)
            {
                Process.Start("browser.exe");
                Console.WriteLine("Маша: 'Включаю Яндекс!'");
                commandRecognized = true;
            }
            else if (hasVkluchi && hasPochta)
            {
                Process.Start("browser.exe", "https://mail.ru");
                Console.WriteLine("Маша: 'Включаю почту!'");
                commandRecognized = true;
            }

            // Если команда сработала, обновляем таймер
            if (commandRecognized)
            {
                lastActionTime = DateTime.Now;
                Console.WriteLine("Маша: 'Жду следующую команду еще 10 секунд...'");
            }
        }
    }



}
