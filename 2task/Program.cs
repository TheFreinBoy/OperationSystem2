using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Text.Json;
using System.Threading.Tasks;

class Program
{
    const string STORAGE_FILE = "process_groups.json";

    static Dictionary<string, List<int>> groups = new(StringComparer.OrdinalIgnoreCase);

    static int Main(string[] args)
    {
        Load();

        if (args.Length == 0)
        {
            PrintHelp();
            return 0;
        }

        var cmd = args[0].ToLowerInvariant();

        try
        {
            return cmd switch
            {
                "help" or "-h" or "--help" => HelpCmd(),
                "create" => CreateCmd(args),
                "delete" => DeleteCmd(args),
                "list-groups" => ListGroupsCmd(),
                "list" => ListCmd(args),
                "add" => AddCmd(args),
                "add-name" => AddByNameCmd(args),
                "remove" => RemoveCmd(args),
                "kill" => KillCmd(args).Result,
                "refresh" => RefreshCmd(args),
                "show-all" => ShowAllCmd(),
                _ => UnknownCmd(cmd)
            };
        }
        finally
        {
            Save();
        }
    }

    static int UnknownCmd(string cmd)
    {
        Console.WriteLine($"Невідома команда: {cmd}");
        PrintHelp();
        return 1;
    }

    static int HelpCmd()
    {
        PrintHelp();
        return 0;
    }

    static void PrintHelp()
    {
        Console.WriteLine(@"Керування іменованими групами процесів.
Команди:
  help                          Показати довідку
  create <group>                Створити групу
  delete <group>                Видалити групу
  list-groups                   Показати всі групи
  list <group>                  Показати процеси у групі
  show-all                      Показати групи та всі живі процеси
  add <group> <pid>             Додати PID у групу
  add-name <group> <name>       Додати всі живі процеси за назвою (без .exe)
  remove <group> <pid>          Видалити PID із групи
  refresh <group>               Видалити неіснуючі процеси з групи
  kill <group> [--force]        Зупинити всі процеси у групі (force — примусово)
Файл збереження груп: " + STORAGE_FILE);
    }

    static int CreateCmd(string[] args)
    {
        if (args.Length < 2) { Console.WriteLine("Вкажіть назву групи."); return 1; }
        var name = args[1];
        if (groups.ContainsKey(name)) { Console.WriteLine("Група вже існує."); return 1; }
        groups[name] = new List<int>();
        Console.WriteLine($"Групу '{name}' створено.");
        return 0;
    }

    static int DeleteCmd(string[] args)
    {
        if (args.Length < 2) { Console.WriteLine("Вкажіть назву групи."); return 1; }
        var name = args[1];
        if (!groups.Remove(name)) { Console.WriteLine("Групу не знайдено."); return 1; }
        Console.WriteLine($"Групу '{name}' видалено.");
        return 0;
    }

    static int ListGroupsCmd()
    {
        if (groups.Count == 0) { Console.WriteLine("Груп поки немає."); return 0; }
        foreach (var kv in groups)
        {
            Console.WriteLine($"{kv.Key} : {kv.Value.Count} PID");
        }
        return 0;
    }

    static int ListCmd(string[] args)
    {
        if (args.Length < 2) { Console.WriteLine("Вкажіть назву групи."); return 1; }
        var name = args[1];
        if (!groups.TryGetValue(name, out var list)) { Console.WriteLine("Групу не знайдено."); return 1; }
        if (list.Count == 0) { Console.WriteLine("Група порожня."); return 0; }

        foreach (var pid in list.ToList())
        {
            PrintPidInfo(pid);
        }
        return 0;
    }

    static int ShowAllCmd()
    {
        if (groups.Count == 0) { Console.WriteLine("Груп немає."); return 0; }
        foreach (var kv in groups)
        {
            Console.WriteLine($"== {kv.Key} ({kv.Value.Count} PID):");
            if (kv.Value.Count == 0) { Console.WriteLine("  (порожньо)"); continue; }
            foreach (var pid in kv.Value.ToList())
                PrintPidInfo(pid, "  ");
        }
        return 0;
    }

    static int AddCmd(string[] args)
    {
        if (args.Length < 3) { Console.WriteLine("Використання: add <group> <pid>"); return 1; }
        var name = args[1];
        if (!groups.ContainsKey(name)) { Console.WriteLine("Групу не знайдено."); return 1; }
        if (!int.TryParse(args[2], out int pid)) { Console.WriteLine("PID має бути числом."); return 1; }
        if (groups[name].Contains(pid)) { Console.WriteLine("Процес уже є в групі."); return 1; }

        try
        {
            var p = Process.GetProcessById(pid);
            groups[name].Add(pid);
            Console.WriteLine($"Додано PID {pid} ({p.ProcessName}) у групу '{name}'.");
            return 0;
        }
        catch
        {
            Console.WriteLine("Процес з таким PID не знайдено (не живий).");
            return 1;
        }
    }

    static int AddByNameCmd(string[] args)
    {
        if (args.Length < 3) { Console.WriteLine("Використання: add-name <group> <processName>"); return 1; }
        var name = args[1];
        if (!groups.ContainsKey(name)) { Console.WriteLine("Групу не знайдено."); return 1; }
        var procName = args[2];
        var procs = Process.GetProcessesByName(procName);

        if (procs.Length == 0)
        {
            Console.WriteLine("Процесів з такою назвою не знайдено.");
            return 1;
        }

        int added = 0;
        foreach (var p in procs)
        {
            if (!groups[name].Contains(p.Id))
            {
                groups[name].Add(p.Id);
                Console.WriteLine($"Додано PID {p.Id} ({p.ProcessName}).");
                added++;
            }
        }

        Console.WriteLine($"Усього додано: {added}.");
        return 0;
    }

    static int RemoveCmd(string[] args)
    {
        if (args.Length < 3) { Console.WriteLine("Використання: remove <group> <pid>"); return 1; }
        var name = args[1];
        if (!groups.ContainsKey(name)) { Console.WriteLine("Групу не знайдено."); return 1; }
        if (!int.TryParse(args[2], out int pid)) { Console.WriteLine("PID має бути числом."); return 1; }
        if (!groups[name].Remove(pid)) { Console.WriteLine("Цей PID відсутній у групі."); return 1; }

        Console.WriteLine($"PID {pid} видалено з групи '{name}'.");
        return 0;
    }

    static async Task<int> KillCmd(string[] args)
    {
        if (args.Length < 2) { Console.WriteLine("Вкажіть назву групи."); return 1; }

        var name = args[1];
        if (!groups.TryGetValue(name, out var list)) { Console.WriteLine("Групу не знайдено."); return 1; }
        if (list.Count == 0) { Console.WriteLine("Група порожня."); return 0; }

        bool force = args.Contains("--force");
        Console.WriteLine($"Зупиняю групу '{name}' ({list.Count} PID) {(force ? "[ПРИМУСОВО]" : "")}");

        var pids = list.ToList();

        foreach (var pid in pids)
        {
            try
            {
                var proc = Process.GetProcessById(pid);
                Console.WriteLine($"  Зупиняю {pid} ({proc.ProcessName})...");

                if (force)
                {
                    proc.Kill(entireProcessTree: true);
                }
                else
                {
                    try
                    {
                        if (!proc.CloseMainWindow())
                            proc.Kill();
                    }
                    catch
                    {
                        proc.Kill();
                    }
                }

                await Task.Run(() => proc.WaitForExit(3000));
                Console.WriteLine("    Завершено.");
            }
            catch
            {
                Console.WriteLine($"  PID {pid} вже не існує.");
            }
            finally
            {
                groups[name].Remove(pid);
            }
        }

        Console.WriteLine("Готово.");
        return 0;
    }

    static int RefreshCmd(string[] args)
    {
        if (args.Length < 2) { Console.WriteLine("Вкажіть назву групи."); return 1; }

        var name = args[1];
        if (!groups.TryGetValue(name, out var list))
        {
            Console.WriteLine("Групу не знайдено.");
            return 1;
        }

        var before = list.Count;
        list.RemoveAll(pid => !IsProcessAlive(pid));
        Console.WriteLine($"Оновлення: видалено {before - list.Count} неіснуючих PID.");
        return 0;
    }

    static void PrintPidInfo(int pid, string indent = "")
    {
        if (IsProcessAlive(pid))
        {
            try
            {
                var p = Process.GetProcessById(pid);
                Console.WriteLine($"{indent}{pid}  {p.ProcessName}  (Потоків: {p.Threads.Count})");
            }
            catch
            {
                Console.WriteLine($"{indent}{pid}  (живий, часткова інформація недоступна)");
            }
        }
        else
        {
            Console.WriteLine($"{indent}{pid}  (не працює)");
        }
    }

    static bool IsProcessAlive(int pid)
    {
        try
        {
            Process.GetProcessById(pid);
            return true;
        }
        catch { return false; }
    }

    static void Load()
    {
        try
        {
            if (!File.Exists(STORAGE_FILE)) return;
            var json = File.ReadAllText(STORAGE_FILE);
            var data = JsonSerializer.Deserialize<Dictionary<string, List<int>>>(json);
            if (data != null)
                groups = new Dictionary<string, List<int>>(data, StringComparer.OrdinalIgnoreCase);
        }
        catch
        {
            Console.WriteLine("Не вдалося завантажити файл груп.");
        }
    }

    static void Save()
    {
        try
        {
            var json = JsonSerializer.Serialize(groups, new JsonSerializerOptions { WriteIndented = true });
            File.WriteAllText(STORAGE_FILE, json);
        }
        catch
        {
            Console.WriteLine("Не вдалося зберегти групи.");
        }
    }
}
