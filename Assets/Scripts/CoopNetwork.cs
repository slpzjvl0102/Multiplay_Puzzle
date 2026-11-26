using System;
using System.IO;
using System.Net;
using System.Net.Sockets;
using System.Text;
using System.Threading;
using System.Collections.Concurrent;
using UnityEngine;
namespace PriorityVolumes
{
    [Serializable]
    public class CoopWorld
    {
        public string stageId = "legacy", stageName = "Coop", stageRunId = "", stagePhase = "Playing";
        public int stageIndex, stageCount = 1, placementRevision, poseEpoch;
        public bool requireKey;
        public float pingLifetime = 5;
        public StageGrid grid = new StageGrid();
        public string[] blockIds = Array.Empty<string>(), collected = Array.Empty<string>();
        public Vector3 horizontalVelocity;
        public float verticalVelocity;
        public int revision, session, lastSupport = 0;
        public bool control, signal, won;
        public Vector3[] positions;
        public int[] order, locked;
        public BlockDefinition[] definitions;
        public InventoryDefinition[] catalog = Array.Empty<InventoryDefinition>();
        public int[] inventory = Array.Empty<int>(), typeIndices = Array.Empty<int>();
        public Vector3 body, observer;
        public float yaw, pitch;

        public CoopWorld Copy() => JsonUtility.FromJson<CoopWorld>(JsonUtility.ToJson(this));
    }

    [Serializable]
    public class CoopWire
    {
        public string transitionId;
        public int transitionSequence, sceneIndex;
        public int protocol = 2, session, sequence, captureRevision;
        public string stageRunId, objectId, blockId, solidId;
        public Vector3 localPoint, rayOrigin, rayDirection, horizontalVelocity;
        public float verticalVelocity, lifetime;
        public string type, text, image, hash;
        public CoopWorld world;
        public Vector3 body, observer;
        public float yaw, pitch;
        public int revision, request, photoId, solids, visibleStructures, visibleClues;
        public bool control;
    }

    // Plain length-limited newline JSON over TCP; only one explorer is accepted.
    // Reads/writes run on background threads. Unity objects are touched only on main thread.
    public sealed class CoopLink : IDisposable
    {
        public const int MaxMessageBytes = 4 * 1024 * 1024;
        public readonly ConcurrentQueue<string> received = new ConcurrentQueue<string>();
        readonly ConcurrentQueue<string> outgoing = new ConcurrentQueue<string>();
        readonly AutoResetEvent wake = new AutoResetEvent(false);
        TcpClient client;
        TcpListener listener;
        volatile bool live, closing;
        public volatile string status = "Not connected";

        public bool Connected => live;

        public bool Hosting => listener != null;

        public void Host(int port)
        {
            Dispose();
            closing = false;
            listener = new TcpListener(IPAddress.Any, port);
            listener.Start(2);
            status = "Waiting for explorer";
        }

        public void PollAccept()
        {
            if (listener == null || !listener.Pending())
                return;
            var incoming = listener.AcceptTcpClient();
            if (live)
            {
                incoming.Close();
                return;
            }
            Attach(incoming);
        }

        public void Join(string ip, int port)
        {
            Dispose();
            closing = false;
            status = "Connecting";
            new Thread(() =>
            {
                var c = new TcpClient();
                try
                {
                    var task = c.ConnectAsync(ip, port);
                    if (!task.Wait(4000))
                        throw new IOException("Connect timeout");
                    if (closing)
                    {
                        c.Close();
                        return;
                    }
                    Attach(c);
                }
                catch (Exception e)
                {
                    c.Close();
                    status = "Connection failed: " + e.Message;
                }
            })
            {
                IsBackground = true
            }.Start();
        }

        void Attach(TcpClient c)
        {
            client = c;
            c.NoDelay = true;
            c.SendTimeout = 5000;
            live = true;
            status = "Connected";
            while (outgoing.TryDequeue(out _))
            {
            }
            received.Enqueue("{\"type\":\"connected\"}");
            new Thread(() => ReadLoop(c)) { IsBackground = true }.Start();
            new Thread(() => WriteLoop(c)) { IsBackground = true }.Start();
        }

        void ReadLoop(TcpClient c)
        {
            try
            {
                var stream = c.GetStream();
                var bytes = new byte[8192];
                var line = new MemoryStream();
                while (live && !closing && client == c)
                {
                    int count = stream.Read(bytes, 0, bytes.Length);
                    if (count == 0)
                        break;
                    for (int i = 0; i < count; i++)
                    {
                        if (bytes[i] == 10)
                        {
                            received.Enqueue(Encoding.UTF8.GetString(line.ToArray()));
                            line.SetLength(0);
                        }
                        else
                        {
                            line.WriteByte(bytes[i]);
                            if (line.Length > MaxMessageBytes)
                                throw new IOException("Message exceeds 4 MB");
                        }
                    }
                }
            }
            catch (Exception e)
            {
                status = e.Message;
            }
            finally
            {
                Drop(c);
            }
        }

        void WriteLoop(TcpClient c)
        {
            try
            {
                var stream = c.GetStream();
                while (live && !closing && client == c)
                {
                    if (outgoing.TryDequeue(out var line))
                    {
                        byte[] bytes = Encoding.UTF8.GetBytes(line + "\n");
                        stream.Write(bytes, 0, bytes.Length);
                    }
                    else
                        wake.WaitOne(100);
                }
            }
            catch (Exception e)
            {
                status = e.Message;
            }
            finally
            {
                Drop(c);
            }
        }

        void Drop(TcpClient c)
        {
            if (client != c)
                return;
            live = false;
            status = "Disconnected / reconnect available";
            try
            {
                c.Close();
            }
            catch { }
            received.Enqueue("{\"type\":\"disconnected\"}");
            wake.Set();
        }

        public void Send(CoopWire message)
        {
            if (!live)
                return;
            var json = JsonUtility.ToJson(message);
            if (Encoding.UTF8.GetByteCount(json) > MaxMessageBytes)
                throw new IOException("Message exceeds 4 MB");
            outgoing.Enqueue(json);
            wake.Set();
        }

        public void Dispose()
        {
            closing = true;
            live = false;
            try
            {
                listener?.Stop();
                client?.Close();
            }
            catch { }
            listener = null;
            client = null;
            wake.Set();
        }
    }
}
