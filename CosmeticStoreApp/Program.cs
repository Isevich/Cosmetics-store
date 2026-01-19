using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Text;

namespace CosmeticStoreApp
{
    // --- КЛАСИ ДАНИХ ---

    class User
    {
        public string Login { get; set; }
        public string PasswordHash { get; set; }
        public bool IsAdmin { get; set; } // Нове поле: чи це адміністратор

        // Формат у файлі: Login|PasswordHash|IsAdmin
        public override string ToString() => $"{Login}|{PasswordHash}|{IsAdmin}";

        public static User FromString(string line)
        {
            var parts = line.Split('|');
            // Якщо у файлі старий формат (2 частини), вважаємо що це не адмін
            bool isAdmin = parts.Length > 2 ? bool.Parse(parts[2]) : false;

            return new User
            {
                Login = parts[0],
                PasswordHash = parts[1],
                IsAdmin = isAdmin
            };
        }
    }

    class CosmeticProduct
    {
        public int Id { get; set; }
        public string Name { get; set; }
        public string Brand { get; set; }
        public string Category { get; set; }
        public double Price { get; set; }

        public override string ToString() => $"{Id}|{Name}|{Brand}|{Category}|{Price}";

        public static CosmeticProduct FromString(string line)
        {
            var parts = line.Split('|');
            return new CosmeticProduct
            {
                Id = int.Parse(parts[0]),
                Name = parts[1],
                Brand = parts[2],
                Category = parts[3],
                Price = double.Parse(parts[4])
            };
        }
    }

    class Order
    {
        public int Id { get; set; }
        public string UserLogin { get; set; }
        public DateTime Date { get; set; }
        public double TotalPrice { get; set; }
        public string ItemsSummary { get; set; }

        public override string ToString() => $"{Id}|{UserLogin}|{Date}|{TotalPrice}|{ItemsSummary}";

        public static Order FromString(string line)
        {
            var parts = line.Split('|');
            return new Order
            {
                Id = int.Parse(parts[0]),
                UserLogin = parts[1],
                Date = DateTime.Parse(parts[2]),
                TotalPrice = double.Parse(parts[3]),
                ItemsSummary = parts[4]
            };
        }
    }

    class Program
    {
        static List<CosmeticProduct> products = new List<CosmeticProduct>();
        static List<User> users = new List<User>();
        static List<Order> orders = new List<Order>();
        static List<CosmeticProduct> currentCart = new List<CosmeticProduct>();
        static User currentUser = null;

        static string productsPath = "products.txt";
        static string usersPath = "users.txt";
        static string ordersPath = "orders.txt";

        static void Main(string[] args)
        {
            Console.OutputEncoding = Encoding.Unicode;
            Console.InputEncoding = Encoding.Unicode;

            LoadData();
            LoadUsers();
            LoadOrders();

            // Перевірка на наявність адміна (Bootstrap)
            // Якщо користувачів немає взагалі, створюємо admin/admin
            if (users.Count == 0)
            {
                users.Add(new User
                {
                    Login = "admin",
                    PasswordHash = HashPassword("admin"),
                    IsAdmin = true
                });
                SaveUsers();
            }

            while (currentUser == null)
            {
                Console.Clear();
                Console.WriteLine("=== «Магазин Косметики: Вхід» ===");
                Console.WriteLine("1. Вхід");
                Console.WriteLine("2. Реєстрація (Тільки для клієнтів)");
                Console.WriteLine("0. Вихід");
                Console.Write("\nВаш вибір: ");

                string choice = Console.ReadLine();
                switch (choice)
                {
                    case "1": LoginUser(); break;
                    case "2": RegisterUser(); break;
                    case "0": return;
                }
            }

            RunMainMenu();
        }

        static void RunMainMenu()
        {
            bool running = true;
            while (running)
            {
                Console.Clear();
                string roleTitle = currentUser.IsAdmin ? "[АДМІНІСТРАТОР]" : "[КЛІЄНТ]";
                Console.WriteLine($"=== Вітаємо, {currentUser.Login}! {roleTitle} ===");

                Console.WriteLine("-- ЗАГАЛЬНЕ --");
                Console.WriteLine("1. Переглянути каталог");
                Console.WriteLine("2. Пошук товару");
                Console.WriteLine("3. Фільтр за категорією");
                Console.WriteLine("4. Список категорій");

                Console.WriteLine("\n-- ПОКУПКИ --");
                Console.WriteLine("5. Додати товар у кошик");
                Console.WriteLine("6. Кошик та Оформлення");
                Console.WriteLine("7. Мої замовлення");

                // Меню адміна показуємо тільки якщо IsAdmin == true
                if (currentUser.IsAdmin)
                {
                    Console.WriteLine("\n-- АДМІНІСТРУВАННЯ --");
                    Console.WriteLine("8. Додати товар");
                    Console.WriteLine("9. Редагувати товар");
                    Console.WriteLine("10. Видалити товар");
                    Console.WriteLine("11. Переглянути всі замовлення (Звіт)");
                }

                Console.WriteLine("\n0. Вихід");
                Console.Write("\nОберіть дію: ");

                string choice = Console.ReadLine();

                switch (choice)
                {
                    // Доступно всім
                    case "1": ViewProducts(products); WaitForKey(); break;
                    case "2": SearchProduct(); WaitForKey(); break;
                    case "3": FilterProducts(); WaitForKey(); break;
                    case "4": ShowCategories(); WaitForKey(); break;
                    case "5": AddToCart(); break;
                    case "6": ViewCartAndCheckout(); break;
                    case "7": ViewMyOrders(); WaitForKey(); break;

                    // Доступно тільки Адміну
                    case "8":
                        if (currentUser.IsAdmin) AddProduct();
                        else AccessDenied();
                        break;
                    case "9":
                        if (currentUser.IsAdmin) EditProduct();
                        else AccessDenied();
                        break;
                    case "10":
                        if (currentUser.IsAdmin) DeleteProduct();
                        else AccessDenied();
                        break;
                    case "11":
                        if (currentUser.IsAdmin) ViewAllOrdersAdmin();
                        else AccessDenied();
                        break;

                    case "0": running = false; break;
                    default: break;
                }
            }
        }

        static void AccessDenied()
        {
            Console.WriteLine("\nУ вас немає прав для виконання цієї операції.");
            WaitForKey();
        }

        // --- МЕТОДИ ДЛЯ КЛІЄНТА (КОШИК) ---

        static void AddToCart()
        {
            ViewProducts(products);
            Console.Write("\nВведіть ID товару: ");
            if (int.TryParse(Console.ReadLine(), out int id))
            {
                var product = products.FirstOrDefault(p => p.Id == id);
                if (product != null)
                {
                    currentCart.Add(product);
                    Console.WriteLine($"\n'{product.Name}' додано у кошик.");
                }
                else Console.WriteLine("Товар не знайдено.");
            }
            WaitForKey();
        }

        static void ViewCartAndCheckout()
        {
            Console.WriteLine("\n--- ВАШ КОШИК ---");
            if (currentCart.Count == 0)
            {
                Console.WriteLine("Порожньо.");
                WaitForKey();
                return;
            }

            double total = 0;
            foreach (var p in currentCart)
            {
                Console.WriteLine($"- {p.Name}: {p.Price} грн");
                total += p.Price;
            }
            Console.WriteLine($"\nРАЗОМ: {total} грн");

            Console.Write("\nОформити замовлення? (y/n): ");
            if (Console.ReadLine().ToLower() == "y")
            {
                int newId = orders.Count > 0 ? orders.Max(o => o.Id) + 1 : 1;
                string summary = string.Join(", ", currentCart.Select(p => p.Name));

                orders.Add(new Order
                {
                    Id = newId,
                    UserLogin = currentUser.Login,
                    Date = DateTime.Now,
                    TotalPrice = total,
                    ItemsSummary = summary
                });
                SaveOrders();
                currentCart.Clear();
                Console.WriteLine("Замовлення успішне!");
                WaitForKey();
            }
        }

        static void ViewMyOrders()
        {
            Console.WriteLine($"\n--- ІСТОРІЯ ЗАМОВЛЕНЬ ({currentUser.Login}) ---");
            var myOrders = orders.Where(o => o.UserLogin == currentUser.Login).ToList();
            PrintOrdersList(myOrders);
        }

        // --- МЕТОДИ АДМІНІСТРАТОРА ---

        static void AddProduct()
        {
            Console.WriteLine("\n--- [АДМІН] ДОДАВАННЯ ТОВАРУ ---");
            int newId = products.Count > 0 ? products.Max(p => p.Id) + 1 : 1;
            string name = GetValidString("Назва: ");
            string brand = GetValidString("Бренд: ");
            string category = GetValidString("Категорія: ");
            double price = GetValidPrice();

            products.Add(new CosmeticProduct { Id = newId, Name = name, Brand = brand, Category = category, Price = price });
            SaveData();
            Console.WriteLine("Товар додано.");
            WaitForKey();
        }

        static void EditProduct()
        {
            Console.WriteLine("\n--- [АДМІН] РЕДАГУВАННЯ ---");
            ViewProducts(products);
            Console.Write("ID для зміни: ");
            if (int.TryParse(Console.ReadLine(), out int id))
            {
                var p = products.FirstOrDefault(x => x.Id == id);
                if (p != null)
                {
                    Console.Write("Нова назва (Enter - пропуск): ");
                    string v = Console.ReadLine(); if (!string.IsNullOrWhiteSpace(v)) p.Name = v;
                    Console.Write("Новий бренд (Enter - пропуск): ");
                    v = Console.ReadLine(); if (!string.IsNullOrWhiteSpace(v)) p.Brand = v;
                    Console.Write("Нова категорія (Enter - пропуск): ");
                    v = Console.ReadLine(); if (!string.IsNullOrWhiteSpace(v)) p.Category = v;

                    Console.Write("Нова ціна (Enter - пропуск): ");
                    string pr = Console.ReadLine();
                    if (double.TryParse(pr, out double newPr) && newPr >= 0) p.Price = newPr;

                    SaveData();
                    Console.WriteLine("Зміни збережено.");
                }
            }
            WaitForKey();
        }

        static void DeleteProduct()
        {
            Console.WriteLine("\n--- [АДМІН] ВИДАЛЕННЯ ---");
            ViewProducts(products);
            Console.Write("ID для видалення: ");
            if (int.TryParse(Console.ReadLine(), out int id))
            {
                var p = products.FirstOrDefault(x => x.Id == id);
                if (p != null) { products.Remove(p); SaveData(); Console.WriteLine("Видалено."); }
            }
            WaitForKey();
        }

        static void ViewAllOrdersAdmin()
        {
            Console.WriteLine("\n--- [АДМІН] ВСІ ЗАМОВЛЕННЯ МАГАЗИНУ ---");
            PrintOrdersList(orders);
        }

        // --- ЗАГАЛЬНІ МЕТОДИ ---

        static void PrintOrdersList(List<Order> list)
        {
            if (list.Count == 0) Console.WriteLine("Список порожній.");
            else
            {
                foreach (var o in list)
                {
                    Console.WriteLine($"#{o.Id} | Клієнт: {o.UserLogin} | {o.Date} | Сума: {o.TotalPrice}");
                    Console.WriteLine($"   Товари: {o.ItemsSummary}");
                    Console.WriteLine("-");
                }
            }
            WaitForKey();
        }

        static void ShowCategories()
        {
            var cats = products.Select(p => p.Category).Distinct();
            Console.WriteLine("\nКатегорії:");
            foreach (var c in cats) Console.WriteLine($"- {c}");
            WaitForKey();
        }

        static void ViewProducts(List<CosmeticProduct> list)
        {
            Console.WriteLine("\n--- КАТАЛОГ ---");
            Console.WriteLine("{0,-3} {1,-15} {2,-15} {3,-15} {4,-10}", "ID", "Назва", "Бренд", "Категорія", "Ціна");
            foreach (var p in list)
                Console.WriteLine("{0,-3} {1,-15} {2,-15} {3,-15} {4,-10}", p.Id, p.Name, p.Brand, p.Category, p.Price);
        }

        static void SearchProduct()
        {
            string q = GetValidString("Пошук: ").ToLower();
            ViewProducts(products.Where(p => p.Name.ToLower().Contains(q)).ToList());
        }

        static void FilterProducts()
        {
            string c = GetValidString("Категорія: ").ToLower();
            ViewProducts(products.Where(p => p.Category.ToLower() == c).ToList());
        }

        // --- АВТОРИЗАЦІЯ ---

        // --- ОНОВЛЕНИЙ МЕТОД РЕЄСТРАЦІЇ З ВАЛІДАЦІЄЮ ---
        static void RegisterUser()
        {
            Console.WriteLine("\n--- Реєстрація нового клієнта ---");

            string login;
            while (true)
            {
                login = GetValidString("Введіть новий логін (мін. 3 символи): ");

                // 1. Перевірка довжини
                if (login.Length < 3)
                {
                    Console.WriteLine("Помилка: Логін занадто короткий. Потрібно мінімум 3 символи.");
                    continue;
                }

                // 2. Перевірка на заборонені символи (щоб не ламати файл)
                if (login.Contains("|"))
                {
                    Console.WriteLine("Помилка: Логін не може містити символ '|'.");
                    continue;
                }

                // 3. Перевірка на унікальність
                if (users.Any(u => u.Login == login))
                {
                    Console.WriteLine("Помилка: Такий логін вже зайнятий. Спробуйте інший.");
                    continue;
                }

                // Якщо всі перевірки пройдено — виходимо з циклу
                break;
            }

            string password;
            while (true)
            {
                password = GetValidString("Введіть пароль (мін. 4 символи): ");

                // 1. Перевірка довжини пароля
                if (password.Length < 4)
                {
                    Console.WriteLine("Помилка: Пароль має містити мінімум 4 символи.");
                    continue;
                }

                // 2. Перевірка на заборонені символи
                if (password.Contains("|"))
                {
                    Console.WriteLine("Помилка: Пароль не може містити символ '|'.");
                    continue;
                }

                break;
            }

            // Зберігаємо нового користувача (завжди як клієнта, IsAdmin = false)
            users.Add(new User { Login = login, PasswordHash = HashPassword(password), IsAdmin = false });
            SaveUsers();

            Console.WriteLine("Реєстрація успішна! Тепер ви можете увійти в систему.");
            WaitForKey();
        }

        static void LoginUser()
        {
            string l = GetValidString("Логін: ");
            string p = GetValidString("Пароль: ");
            string hash = HashPassword(p);

            var user = users.FirstOrDefault(u => u.Login == l && u.PasswordHash == hash);
            if (user != null) currentUser = user;
            else { Console.WriteLine("Помилка даних."); WaitForKey(); }
        }

        static string HashPassword(string password)
        {
            using (var sha = SHA256.Create())
            {
                return string.Concat(sha.ComputeHash(Encoding.UTF8.GetBytes(password)).Select(b => b.ToString("x2")));
            }
        }

        // --- ДОПОМІЖНІ ---

        static string GetValidString(string t)
        {
            while (true) { Console.Write(t); string s = Console.ReadLine(); if (!string.IsNullOrWhiteSpace(s)) return s; }
        }
        static double GetValidPrice()
        {
            while (true) { Console.Write("Ціна: "); if (double.TryParse(Console.ReadLine(), out double x) && x >= 0) return x; }
        }
        static void WaitForKey() { Console.WriteLine("\nНатисніть клавішу..."); Console.ReadKey(); }
        static void WriteLineString(string f, params object[] a) => Console.WriteLine(string.Format(f, a));

        // --- ФАЙЛИ ---
        static void SaveData() => File.WriteAllLines(productsPath, products.Select(p => p.ToString()), Encoding.UTF8);
        static void LoadData() { if (File.Exists(productsPath)) products = File.ReadAllLines(productsPath, Encoding.UTF8).Select(CosmeticProduct.FromString).ToList(); }

        static void SaveUsers() => File.WriteAllLines(usersPath, users.Select(u => u.ToString()), Encoding.UTF8);
        static void LoadUsers() { if (File.Exists(usersPath)) users = File.ReadAllLines(usersPath, Encoding.UTF8).Select(User.FromString).ToList(); }

        static void SaveOrders() => File.WriteAllLines(ordersPath, orders.Select(o => o.ToString()), Encoding.UTF8);
        static void LoadOrders() { if (File.Exists(ordersPath)) orders = File.ReadAllLines(ordersPath, Encoding.UTF8).Select(Order.FromString).ToList(); }
    }
}