using System;
using System.Collections.Generic;

namespace BIMPlugins.Families.Classes
{
    public static class RandomValueGenerator
    {
        private static readonly Random _random = new Random();

        // A step from min up to max; the step is greater than zero and min is not greater than max.
        public static int GenerateRandomInt(int min, int max, int step) => min + _random.Next((max - min) / step + 1) * step;

        public static int GenerateRandomBool() => _random.Next(2);

        public static T GetRandomItem<T>(IReadOnlyList<T> items) => items[_random.Next(items.Count)];
    }
}
