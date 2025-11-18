using System.Collections.Generic;
using System.Text;
using UnityEngine;

public static class RedBattleLogger
{
    const int k_MaxEntries = 256;
    static readonly Queue<string> s_Entries = new Queue<string>(k_MaxEntries);
    static bool s_Enabled = true;

    public static void Initialize(string context)
    {
        s_Entries.Clear();
        s_Enabled = true;
        Log($"=== Battle start: {context} ===");
    }

    public static void Disable()
    {
        s_Enabled = false;
        s_Entries.Clear();
    }

    public static void Log(string message)
    {
        if (!s_Enabled)
        {
            return;
        }

        string entry = $"[{Time.timeSinceLevelLoad:0.00}s] {message}";
        if (s_Entries.Count >= k_MaxEntries)
        {
            s_Entries.Dequeue();
        }
        s_Entries.Enqueue(entry);
        Debug.Log(entry);
    }

    public static void FlushToConsole(string header = "RedBattleLogger dump")
    {
        if (!s_Enabled || s_Entries.Count == 0)
        {
            return;
        }

        StringBuilder builder = new StringBuilder();
        builder.AppendLine(header);
        foreach (var entry in s_Entries)
        {
            builder.AppendLine(entry);
        }
        Debug.Log(builder.ToString());
        s_Entries.Clear();
    }
}
