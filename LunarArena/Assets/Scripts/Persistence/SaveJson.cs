namespace Lunar.Storage
{
    using System;
    using System.Collections.Generic;
    using System.Text;

    // Only used after JsonUtility has loaded a known snapshot. Preserve the original
    // whenever a difference cannot be explained by whitespace or object key order.
    internal sealed class SaveJson
    {
        private readonly string text;
        private int index;

        private SaveJson(string json) => text = json;

        internal static bool Equivalent(string original, string normalized)
        {
            if (original == normalized) return true;
            try
            {
                return new SaveJson(original).Canonical() == new SaveJson(normalized).Canonical();
            }
            catch (FormatException) { return false; }
        }

        private string Canonical()
        {
            string result = Value(0);
            if (Peek() != '\0' || index != text.Length) throw new FormatException();
            return result;
        }

        private char Peek()
        {
            while (index < text.Length && " \r\n\t".Contains(text[index])) index++;
            return index < text.Length ? text[index] : '\0';
        }

        private bool Take(char token)
        {
            if (Peek() != token) return false;
            index++;
            return true;
        }

        private string Quoted()
        {
            int start = index;
            if (!Take('"')) throw new FormatException();
            while (index < text.Length)
            {
                char current = text[index++];
                if (current == '"') return text.Substring(start, index - start);
                if (current == '\\') index++;
            }
            throw new FormatException();
        }

        private string Value(int depth)
        {
            if (depth > 64) throw new FormatException();
            if (Take('{'))
            {
                if (Take('}')) return "{}";
                var fields = new SortedDictionary<string, string>(StringComparer.Ordinal);
                do
                {
                    if (Peek() != '"') throw new FormatException();
                    string key = Quoted();
                    if (!Take(':') || fields.ContainsKey(key)) throw new FormatException();
                    fields.Add(key, Value(depth + 1));
                } while (Take(','));
                if (!Take('}')) throw new FormatException();
                var result = new StringBuilder("{");
                foreach (var field in fields)
                    result.Append(field.Key).Append(':').Append(field.Value).Append(',');
                result.Length--;
                return result.Append('}').ToString();
            }
            if (Take('['))
            {
                if (Take(']')) return "[]";
                var result = new StringBuilder("[");
                do { result.Append(Value(depth + 1)).Append(','); } while (Take(','));
                if (!Take(']')) throw new FormatException();
                result.Length--;
                return result.Append(']').ToString();
            }
            if (Peek() == '"') return Quoted();
            int start = index;
            while (index < text.Length && " \t\r\n,]}".IndexOf(text[index]) < 0) index++;
            if (index == start) throw new FormatException();
            return text.Substring(start, index - start);
        }
    }
}
