using System;
using System.Runtime.InteropServices;
using System.Threading;

namespace MemoryAnalysisApp
{
    class Program
    {
        // Win32 API функции для работы с кучей
        [DllImport("kernel32.dll", SetLastError = true)]
        static extern IntPtr HeapCreate(uint flOptions, UIntPtr dwInitialSize, UIntPtr dwMaximumSize);

        [DllImport("kernel32.dll", SetLastError = true)]
        static extern IntPtr HeapAlloc(IntPtr hHeap, uint dwFlags, UIntPtr dwBytes);

        [DllImport("kernel32.dll", SetLastError = true)]
        static extern bool HeapFree(IntPtr hHeap, uint dwFlags, IntPtr lpMem);

        [DllImport("kernel32.dll", SetLastError = true)]
        static extern bool HeapDestroy(IntPtr hHeap);

        // Константы для HeapCreate
        private const uint HEAP_NO_SERIALIZE = 0x00000001;
        private const uint HEAP_GROWABLE = 0x00000002;
        private const uint HEAP_GENERATE_EXCEPTIONS = 0x00000004;
        private const uint HEAP_ZERO_MEMORY = 0x00000008;
        private const uint HEAP_CREATE_ENABLE_EXECUTE = 0x00040000;

        private static IntPtr customHeap = IntPtr.Zero;
        private static bool running = true;
        private static readonly object lockObject = new object();
        private static int[] threadData1 = new int[100000]; // ~400KB
        private static int[] threadData2 = new int[150000]; // ~600KB

        // Поток 1: Работа с массивом и выделение памяти
        static void Thread1Worker()
        {
            Console.WriteLine($"Поток 1 запущен. ID: {Thread.CurrentThread.ManagedThreadId}");

            long iteration = 0;
            while (running)
            {
                // Работа с большим массивом
                for (int i = 0; i < threadData1.Length; i++)
                {
                    threadData1[i] = (int)(DateTime.Now.Ticks % int.MaxValue);
                }

                // Периодически выделяем память в куче
                if (iteration % 100 == 0 && customHeap != IntPtr.Zero)
                {
                    lock (lockObject)
                    {
                        // Выделяем блок памяти размером 1MB
                        IntPtr allocatedMemory = HeapAlloc(customHeap, HEAP_ZERO_MEMORY, (UIntPtr)(1024 * 1024));
                        if (allocatedMemory != IntPtr.Zero)
                        {
                            Console.WriteLine($"Поток 1 выделил 1MB в куче. Итерация: {iteration}");
                            // Освобождаем память через 50 итераций
                            if (iteration % 150 == 0)
                            {
                                HeapFree(customHeap, 0, allocatedMemory);
                                Console.WriteLine($"Поток 1 освободил 1MB из кучи.");
                            }
                        }
                    }
                }

                iteration++;
                Thread.Sleep(100); // Задержка для снижения нагрузки CPU
            }
            Console.WriteLine("Поток 1 завершен.");
        }

        // Поток 2: Генерация данных и работа со строкой
        static void Thread2Worker()
        {
            Console.WriteLine($"Поток 2 запущен. ID: {Thread.CurrentThread.ManagedThreadId}");

            Random random = new Random();
            long iteration = 0;
            string largeString = "";

            while (running)
            {
                // Работа с большим массивом
                for (int i = 0; i < threadData2.Length; i++)
                {
                    threadData2[i] = random.Next();
                }

                // Создаем большую строку
                if (iteration % 50 == 0)
                {
                    largeString = new string('X', 100000); // ~200KB
                    Console.WriteLine($"Поток 2 создал строку размером 100000 символов.");
                }

                // Периодически работаем с кучей
                if (iteration % 120 == 0 && customHeap != IntPtr.Zero)
                {
                    lock (lockObject)
                    {
                        // Выделяем блок памяти размером 512KB
                        IntPtr allocatedMemory = HeapAlloc(customHeap, HEAP_ZERO_MEMORY, (UIntPtr)(512 * 1024));
                        if (allocatedMemory != IntPtr.Zero)
                        {
                            Console.WriteLine($"Поток 2 выделил 512KB в куче. Итерация: {iteration}");
                            // Освобождаем почти сразу
                            Thread.Sleep(50);
                            HeapFree(customHeap, 0, allocatedMemory);
                            Console.WriteLine($"Поток 2 освободил 512KB из кучи.");
                        }
                    }
                }

                iteration++;
                Thread.Sleep(150);
            }
            Console.WriteLine("Поток 2 завершен.");
        }

        // Поток 3: Мониторинг и случайные операции
        static void Thread3Worker()
        {
            Console.WriteLine($"Поток 3 запущен. ID: {Thread.CurrentThread.ManagedThreadId}");

            long iteration = 0;
            byte[][] byteArrays = new byte[10][];

            while (running)
            {
                // Создаем и освобождаем byte arrays
                if (iteration % 80 == 0)
                {
                    int index = (int)(iteration / 80) % byteArrays.Length;
                    byteArrays[index] = new byte[random.Next(1024, 1024 * 1024)]; // от 1KB до 1MB
                    Console.WriteLine($"Поток 3 создал byte array размером {byteArrays[index].Length} байт.");

                    // Освобождаем старый массив (будет собран GC)
                    if (iteration > 0)
                    {
                        byteArrays[(index + 5) % byteArrays.Length] = null;
                    }
                }

                iteration++;
                Thread.Sleep(200);
            }
            Console.WriteLine("Поток 3 завершен.");
        }

        // Функция для создания пользовательской кучи
        static void CreateCustomHeap()
        {
            Console.WriteLine("\n=== Создание пользовательской кучи ===");

            // Создаем кучу размером 10MB с возможностью роста
            customHeap = HeapCreate(
                HEAP_NO_SERIALIZE | HEAP_GROWABLE,
                (UIntPtr)(10 * 1024 * 1024), // Начальный размер: 10MB
                UIntPtr.Zero);               // Максимальный размер: без ограничений

            if (customHeap != IntPtr.Zero)
            {
                Console.WriteLine($"Пользовательская куча создана успешно.");
                Console.WriteLine($"Дескриптор кучи: 0x{customHeap.ToInt64():X}");

                // Выделяем несколько блоков в куче для демонстрации
                for (int i = 0; i < 5; i++)
                {
                    IntPtr block = HeapAlloc(customHeap, HEAP_ZERO_MEMORY, (UIntPtr)(256 * 1024)); // 256KB
                    if (block != IntPtr.Zero)
                    {
                        Console.WriteLine($"Выделен блок #{i + 1} размером 256KB в куче.");
                    }
                }
            }
            else
            {
                Console.WriteLine($"Ошибка создания кучи: {Marshal.GetLastWin32Error()}");
            }
        }

        // Функция для увеличения кучи
        static void IncreaseHeap()
        {
            Console.WriteLine("\n=== Увеличение пользовательской кучи ===");

            if (customHeap != IntPtr.Zero)
            {
                // Выделяем еще больше памяти в куче
                for (int i = 0; i < 10; i++)
                {
                    IntPtr block = HeapAlloc(customHeap, HEAP_ZERO_MEMORY, (UIntPtr)(1 * 1024 * 1024)); // 1MB
                    if (block != IntPtr.Zero)
                    {
                        Console.WriteLine($"Дополнительно выделен блок #{i + 1} размером 1MB в куче.");
                    }
                    else
                    {
                        Console.WriteLine($"Не удалось выделить блок #{i + 1}. Ошибка: {Marshal.GetLastWin32Error()}");
                    }
                }
            }
            else
            {
                Console.WriteLine("Куча не создана!");
            }
        }

        static Random random = new Random();

        static void Main(string[] args)
        {
            Console.WriteLine("=== Приложение для анализа памяти процесса ===\n");
            Console.WriteLine($"PID текущего процесса: {System.Diagnostics.Process.GetCurrentProcess().Id}");
            Console.WriteLine($"Имя процесса: {System.Diagnostics.Process.GetCurrentProcess().ProcessName}");
            Console.WriteLine($"64-битный процесс: {Environment.Is64BitProcess}\n");

            // 1. Создаем пользовательскую кучу
            CreateCustomHeap();

            // 2. Запускаем потоки
            Console.WriteLine("\n=== Запуск потоков ===");

            Thread t1 = new Thread(Thread1Worker);
            Thread t2 = new Thread(Thread2Worker);
            Thread t3 = new Thread(Thread3Worker);

            t1.Start();
            Thread.Sleep(200);
            t2.Start();
            Thread.Sleep(200);
            t3.Start();

            // 3. Даем потокам поработать
            Console.WriteLine("\nПотоки работают...");
            Console.WriteLine("Нажмите:");
            Console.WriteLine("  'H' - для увеличения кучи");
            Console.WriteLine("  'I' - для информации о процессе");
            Console.WriteLine("  'Q' - для выхода");

            // 4. Основной цикл управления
            while (true)
            {
                if (Console.KeyAvailable)
                {
                    var key = Console.ReadKey(true).Key;

                    if (key == ConsoleKey.H)
                    {
                        IncreaseHeap();
                    }
                    else if (key == ConsoleKey.I)
                    {
                        ShowProcessInfo();
                    }
                    else if (key == ConsoleKey.Q)
                    {
                        running = false;
                        break;
                    }
                }

                Thread.Sleep(100);
            }

            // 5. Ожидаем завершения потоков
            Console.WriteLine("\nОжидание завершения потоков...");
            t1.Join(3000);
            t2.Join(3000);
            t3.Join(3000);

            // 6. Освобождаем ресурсы
            if (customHeap != IntPtr.Zero)
            {
                Console.WriteLine("\nУничтожение пользовательской кучи...");
                HeapDestroy(customHeap);
                customHeap = IntPtr.Zero;
            }

            Console.WriteLine("\n=== Приложение завершено ===");
            Console.WriteLine("Нажмите любую клавишу для выхода...");
            Console.ReadKey();
        }

        static void ShowProcessInfo()
        {
            var process = System.Diagnostics.Process.GetCurrentProcess();

            Console.WriteLine("\n=== Информация о процессе ===");
            Console.WriteLine($"PID: {process.Id}");
            Console.WriteLine($"Приватная память: {process.PrivateMemorySize64 / 1024 / 1024} MB");
            Console.WriteLine($"Виртуальная память: {process.VirtualMemorySize64 / 1024 / 1024} MB");
            Console.WriteLine($"Рабочий набор: {process.WorkingSet64 / 1024 / 1024} MB");
            Console.WriteLine($"Пиковый рабочий набор: {process.PeakWorkingSet64 / 1024 / 1024} MB");
            Console.WriteLine($"PagedSystemMemorySize64: {process.PagedSystemMemorySize64 / 1024} KB");
            Console.WriteLine($"NonpagedSystemMemorySize64: {process.NonpagedSystemMemorySize64 / 1024} KB");
            Console.WriteLine($"Время работы: {DateTime.Now - process.StartTime}");
            Console.WriteLine($"Количество потоков: {process.Threads.Count}");
            Console.WriteLine("=============================\n");
        }
    }
}