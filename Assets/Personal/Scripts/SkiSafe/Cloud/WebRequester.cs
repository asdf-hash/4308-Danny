using System;
using System.Collections;
using System.Text;
using UnityEngine;
using UnityEngine.Networking;

namespace SkiSafe
{
    /// <summary>One HTTPS call: (status, body); status 0 = no connection. Replaced by a fake in tests.</summary>
    public interface IWebRequester
    {
        void Send(string method, string url, string body, string contentType, string bearer, Action<long, string> done);
    }

    /// <summary>UnityWebRequest on a hidden object that survives scene changes.</summary>
    public sealed class WebRequester : MonoBehaviour, IWebRequester
    {
        const int TimeoutSeconds = 20;

        public static WebRequester Create()
        {
            var go = new GameObject("[SkiSafe Web]") { hideFlags = HideFlags.HideInHierarchy };
            DontDestroyOnLoad(go);
            return go.AddComponent<WebRequester>();
        }

        public void Send(string method, string url, string body, string contentType, string bearer, Action<long, string> done) =>
            StartCoroutine(Run(method, url, body, contentType, bearer, done));

        static IEnumerator Run(string method, string url, string body, string contentType, string bearer, Action<long, string> done)
        {
            using (var r = new UnityWebRequest(url, method))
            {
                r.downloadHandler = new DownloadHandlerBuffer();
                if (body != null) r.uploadHandler = new UploadHandlerRaw(Encoding.UTF8.GetBytes(body)) { contentType = contentType };
                if (!string.IsNullOrEmpty(bearer)) r.SetRequestHeader("Authorization", "Bearer " + bearer);
                r.timeout = TimeoutSeconds;
                yield return r.SendWebRequest();
                bool noLine = r.result == UnityWebRequest.Result.ConnectionError || r.result == UnityWebRequest.Result.DataProcessingError;
                done?.Invoke(noLine ? 0 : r.responseCode, r.downloadHandler.text ?? "");
            }
        }
    }
}
