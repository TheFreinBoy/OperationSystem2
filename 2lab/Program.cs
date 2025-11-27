using System;
using System.Collections.Generic;
using System.Globalization;

class Program
{
    static void Main(string[] args)
    {
        bool positiveOnly = false;

        foreach (var arg in args)
        {
            if (arg == "--positive-only")
                positiveOnly = true;
        }

        string? input = Console.In.ReadToEnd();

        if (string.IsNullOrWhiteSpace(input))
            return;

        string[] parts = input.Split(' ', StringSplitOptions.RemoveEmptyEntries);

        foreach (string part in parts)
        {
            if (double.TryParse(part, NumberStyles.Any, CultureInfo.InvariantCulture, out double num))
            {
                if (positiveOnly && num <= 0)
                    continue;

                Console.WriteLine(num);
            }
        }
    }
}
