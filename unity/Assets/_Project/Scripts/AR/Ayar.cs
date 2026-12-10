using System;
using UnityEngine;

namespace ARaki.AR
{
    /// <summary>
    /// Deneme ayarı okur: PC'de ARAKI_&lt;AD&gt; ortam değişkeni, telefonda uygulamayı başlatan intent'in ekstrası
    /// (adb shell am start -n com.bitirme.kayittest/com.unity3d.player.UnityPlayerGameActivity --es derinlik cpu).
    /// Yeniden derlemeden telefonda farklı ayarları ölçmek için.
    /// </summary>
    public static class Ayar
    {
        public static string Oku(string ad, string varsayilan)
        {
            string env = Environment.GetEnvironmentVariable("ARAKI_" + ad.ToUpperInvariant());
            if (!string.IsNullOrEmpty(env)) return env;
#if UNITY_ANDROID && !UNITY_EDITOR
            try
            {
                using var oyuncu = new AndroidJavaClass("com.unity3d.player.UnityPlayer");
                using var etkinlik = oyuncu.GetStatic<AndroidJavaObject>("currentActivity");
                using var intent = etkinlik.Call<AndroidJavaObject>("getIntent");
                string v = intent?.Call<string>("getStringExtra", ad);
                if (!string.IsNullOrEmpty(v)) return v;
            }
            catch (Exception) { }
#endif
            return varsayilan;
        }
    }
}
