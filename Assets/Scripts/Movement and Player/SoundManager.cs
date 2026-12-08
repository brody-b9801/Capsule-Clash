using System;
using System.Collections.Generic;
using FishNet.Connection;
using FishNet.Object;
using FishNet.Transporting;
using UnityEngine;

public class SoundManager : NetworkBehaviour
{
    [Serializable]
    public struct SoundEntry
    {
        public AudioClip clip;
        [Range(0f, 1f)] public float volume;
    }

    public static SoundManager Local { get; private set; }

    const string BossDimension = "Server";

    [SerializeField] SoundEntry[] sounds;
    [SerializeField] float maxRequestRate = 20f;
    [SerializeField] float maxRequestDistance = 10f;

    readonly Dictionary<NetworkConnection, Queue<float>> rateLimitMap = new Dictionary<NetworkConnection, Queue<float>>();

    void Awake()
    {
        if (Local == null) Local = this;
    }

    void OnDestroy()
    {
        if (Local == this) Local = null;
    }

    public override void OnStartServer()
    {
        base.OnStartServer();
        ServerManager.OnRemoteConnectionState += HandleRemoteConnectionState;
    }

    public override void OnStopServer()
    {
        base.OnStopServer();
        ServerManager.OnRemoteConnectionState -= HandleRemoteConnectionState;
        rateLimitMap.Clear();
    }

    void HandleRemoteConnectionState(NetworkConnection conn, RemoteConnectionStateArgs args)
    {
        if (args.ConnectionState == RemoteConnectionState.Stopped)
            rateLimitMap.Remove(conn);
    }

    public void PlayLocal(int soundId, Vector3 position)
    {
        if (!IsValidId(soundId)) return;
        SoundEntry entry = sounds[soundId];
        AudioSource.PlayClipAtPoint(entry.clip, position, entry.volume);
    }

    public void Play(int soundId, Vector3 position)
    {
        Play(soundId, position, CurrentDimension());
    }

    public void Play(int soundId, Vector3 position, string dimension)
    {
        PlayLocal(soundId, position);
        if (string.IsNullOrEmpty(dimension) || dimension == BossDimension) return;
        RequestSound(soundId, position, dimension);
    }

    [Server]
    public void PlayFromServer(int soundId, Vector3 position, string dimension)
    {
        if (!IsValidId(soundId)) return;
        if (dimension == BossDimension) return;
        BroadcastSound(soundId, position, dimension, -1);
    }

    [ServerRpc(RequireOwnership = false)]
    void RequestSound(int soundId, Vector3 position, string dimension, NetworkConnection conn = null)
    {
        if (!IsValidId(soundId)) return;
        if (string.IsNullOrEmpty(dimension) || dimension == BossDimension) return;
        if (!IsValidPosition(conn, position)) return;
        if (!ValidRequest(conn)) return;
        BroadcastSound(soundId, position, dimension, conn.ClientId);
    }

    [ObserversRpc]
    void BroadcastSound(int soundId, Vector3 position, string dimension, int senderClientId)
    {
        if (LocalConnection != null && LocalConnection.ClientId == senderClientId) return;
        if (CurrentDimension() != dimension) return;
        PlayLocal(soundId, position);
    }

    static string CurrentDimension()
    {
        return PlayerMovement.Local != null ? PlayerMovement.Local.currDimension : null;
    }

    bool IsValidId(int soundId)
    {
        return sounds != null && soundId >= 0 && soundId < sounds.Length && sounds[soundId].clip != null;
    }

    bool IsValidPosition(NetworkConnection conn, Vector3 position)
    {
        if (conn.FirstObject == null) return false;
        return Vector3.Distance(conn.FirstObject.transform.position, position) <= maxRequestDistance;
    }

    bool ValidRequest(NetworkConnection conn)
    {
        if (!rateLimitMap.TryGetValue(conn, out Queue<float> times))
        {
            times = new Queue<float>();
            rateLimitMap[conn] = times;
        }
        while (times.Count > 0 && Time.time - times.Peek() > 1f)
            times.Dequeue();
        if (times.Count >= maxRequestRate) return false;
        times.Enqueue(Time.time);
        return true;
    }
}
