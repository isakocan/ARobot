using System;
using System.IO;
using UnityEngine;

namespace HizliOyun
{
    /// <summary>
    /// Telefonda kendi kendine deneme: uygulamanın dosya klasörüne bırakılan dene.txt (satır başına AROBOT_AD=değer) ortam değişkeni olur.
    /// Dosya okununca silinir, sonraki açılış normal oyundur. PC'de aynı değişkenler doğrudan verilir.
    /// </summary>
    static class DeneAyari
    {
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void Oku()
        {
            if (Application.platform != RuntimePlatform.Android) return;
            string yol = Path.Combine(Application.persistentDataPath, "dene.txt");
            try
            {
                if (!File.Exists(yol)) return;
                var l = File.ReadAllLines(yol); File.Delete(yol);
                foreach (var s in l) { int i = s.IndexOf('='); if (i > 0 && s.StartsWith("AROBOT_", StringComparison.Ordinal)) Environment.SetEnvironmentVariable(s.Substring(0, i).Trim(), s.Substring(i + 1).Trim()); }
                Debug.Log("[HizliOyun] dene.txt okundu, " + l.Length + " satir");
            }
            catch (Exception e) { Debug.LogWarning("[HizliOyun] dene.txt okunamadi: " + e.Message); }
        }
    }
}
