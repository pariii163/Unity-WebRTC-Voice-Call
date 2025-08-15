using NativeWebSocket;
using UnityEngine;
using System.Text;

public class SignalingClient : MonoBehaviour
{
    private WebSocket websocket;
    public delegate void OnMessageDelegate(string message);
    public event OnMessageDelegate OnMessageReceived;

    async void Start()
    {
        websocket = new WebSocket("ws://localhost:3000");

        websocket.OnOpen += () => { Debug.Log("WebSocket opened!"); };
        websocket.OnError += (e) => { Debug.LogError("WebSocket error: " + e); };
        websocket.OnClose += (e) => { Debug.Log("WebSocket closed!"); };
        websocket.OnMessage += (bytes) => {
            string msg = Encoding.UTF8.GetString(bytes);
            Debug.Log("WebSocket message received: " + msg);
            OnMessageReceived?.Invoke(msg);
        };

        await websocket.Connect();
    }

public new async void SendMessage(string msg)
    {
        if (websocket != null && websocket.State == WebSocketState.Open)
        {
            await websocket.SendText(msg);
            Debug.Log("WebSocket message sent: " + msg);
        }
    }

    private void Update()
    {
#if UNITY_WEBGL && !UNITY_EDITOR
        WebSocket.DispatchMessageQueue();
#else
        websocket?.DispatchMessageQueue();
#endif
    }

    private async void OnApplicationQuit()
    {
        if (websocket != null)
        {
            await websocket.Close();
        }
    }
}
