using System;
namespace DarkFantasy
{
    public static class FenceSequence
    {
        // A shuffled bag prevents both immediate repeats and a fixed repeating bank order.
        public static int[] Choose(int variants, int count, int seed)
        {
            if (variants < 1 || count < 0) throw new ArgumentOutOfRangeException();
            var result = new int[count];
            if (variants == 1) return result;

            var random = new System.Random(seed);
            var bag = new int[variants];
            for (int start = 0; start < count; start += variants)
            {
                for (int i = 0; i < variants; i++) bag[i] = i;
                for (int i = variants - 1; i > 0; i--)
                { int j = random.Next(i + 1); (bag[i], bag[j]) = (bag[j], bag[i]); }
                if (start > 0 && bag[0] == result[start - 1])
                { int j = random.Next(1, variants); (bag[0], bag[j]) = (bag[j], bag[0]); }
                Array.Copy(bag, 0, result, start, Math.Min(variants, count - start));
            }
            return result;
        }
    }
}
