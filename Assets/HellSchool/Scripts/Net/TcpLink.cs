using System;
using System.Collections.Concurrent;
using System.IO;
using System.Net;
using System.Net.NetworkInformation;
using System.Net.Sockets;
using System.Threading;

namespace HellSchool
{
    /// <summary>A two-way pipe of messages to the other device. Another kind of connection (an internet relay)
    /// only has to provide this.</summary>
    public interface INetLink : IDisposable
    {
        bool IsOpen { get; }
        void Send(byte[] message);
        /// <summary>Next received message, false when there is none yet.</summary>
        bool TryReceive(out byte[] message);
    }

    /// <summary>
    /// Messages over one TCP connection: 4 bytes of length, then the content. Reading and writing run on their own
    /// threads, so a slow network never holds up a frame. Plain C#, no Unity: checked outside of the editor.
    /// </summary>
    public sealed class TcpLink : INetLink
    {
        public const int MaxMessage = 64 * 1024;
        /// <summary>Unsent messages after which the partner counts as gone (about 10 s of game).</summary>
        const int MaxQueued = 300;

        readonly TcpClient client;
        readonly NetworkStream stream;
        readonly ConcurrentQueue<byte[]> received = new ConcurrentQueue<byte[]>();
        readonly BlockingCollection<byte[]> toSend = new BlockingCollection<byte[]>();
        volatile bool open = true;

        public bool IsOpen => open;

        public TcpLink(TcpClient connected)
        {
            client = connected;
            client.NoDelay = true; // small messages, right away
            stream = client.GetStream();
            Run(ReadLoop, "HellSchool net read");
            Run(WriteLoop, "HellSchool net write");
        }

        static void Run(ThreadStart loop, string name) => new Thread(loop) { IsBackground = true, Name = name }.Start();

        public void Send(byte[] message)
        {
            if (!open) return;
            if (toSend.Count > MaxQueued)
            {
                Close();
                return;
            }
            toSend.Add(message);
        }

        public bool TryReceive(out byte[] message) => received.TryDequeue(out message);

        void ReadLoop()
        {
            try
            {
                var header = new byte[4];
                while (open)
                {
                    Fill(header);
                    int length = header[0] | header[1] << 8 | header[2] << 16 | header[3] << 24;
                    if (length <= 0 || length > MaxMessage) throw new InvalidDataException("bad message length");
                    var message = new byte[length];
                    Fill(message);
                    received.Enqueue(message);
                }
            }
            catch (Exception)
            {
                // closed by either side, or not our game on the other end
            }
            Close();
        }

        void Fill(byte[] buffer)
        {
            int got = 0;
            while (got < buffer.Length)
            {
                int n = stream.Read(buffer, got, buffer.Length - got);
                if (n <= 0) throw new EndOfStreamException();
                got += n;
            }
        }

        void WriteLoop()
        {
            try
            {
                while (open)
                {
                    if (!toSend.TryTake(out var message, 250)) continue;
                    var packet = new byte[message.Length + 4];
                    packet[0] = (byte)message.Length;
                    packet[1] = (byte)(message.Length >> 8);
                    packet[2] = (byte)(message.Length >> 16);
                    packet[3] = (byte)(message.Length >> 24);
                    Buffer.BlockCopy(message, 0, packet, 4, message.Length);
                    stream.Write(packet, 0, packet.Length);
                }
            }
            catch (Exception)
            {
                // the connection is gone
            }
            Close();
        }

        void Close()
        {
            open = false;
            client.Close(); // ends a blocked Read or Write
        }

        public void Dispose() => Close();
    }

    /// <summary>Waits for one partner at a time on a fixed port.</summary>
    public sealed class TcpHost : IDisposable
    {
        public const int Port = 47777;

        readonly TcpListener listener;

        public TcpHost(int port = Port)
        {
            listener = new TcpListener(IPAddress.Any, port);
            listener.Start(2);
        }

        /// <summary>A new connection, or null. Never waits.</summary>
        public TcpLink TryAccept() => listener.Pending() ? new TcpLink(listener.AcceptTcpClient()) : null;

        public void Dispose() => listener.Stop();
    }

    /// <summary>Connects in the background; look at <see cref="Done"/> every frame.</summary>
    public sealed class TcpJoin : IDisposable
    {
        readonly TcpClient client = new TcpClient(AddressFamily.InterNetwork);
        readonly IAsyncResult pending;
        readonly DateTime giveUpAt;

        public TcpLink Link { get; private set; }
        public bool Done { get; private set; }

        public TcpJoin(IPAddress address, int port = TcpHost.Port, double timeoutSeconds = 6)
        {
            giveUpAt = DateTime.UtcNow.AddSeconds(timeoutSeconds);
            try
            {
                pending = client.BeginConnect(address, port, null, null);
            }
            catch (Exception)
            {
                Done = true; // no network at all
            }
        }

        /// <summary>After it is <see cref="Done"/>, a null <see cref="Link"/> means nobody answered.</summary>
        public void Update()
        {
            if (Done) return;
            if (pending.IsCompleted)
            {
                Done = true;
                try
                {
                    client.EndConnect(pending);
                    Link = new TcpLink(client);
                }
                catch (Exception)
                {
                    client.Close();
                }
            }
            else if (DateTime.UtcNow > giveUpAt)
            {
                Done = true;
                client.Close();
            }
        }

        public void Dispose()
        {
            if (!Done) client.Close();
            Done = true;
        }
    }

    public static class LocalAddress
    {
        /// <summary>Address of this device that others in the same network can reach, or null without a network.</summary>
        public static IPAddress Find()
        {
            try
            {
                // "Connecting" UDP sends nothing, it only asks the system which network card leads outside.
                using (var socket = new Socket(AddressFamily.InterNetwork, SocketType.Dgram, ProtocolType.Udp))
                {
                    socket.Connect(new IPEndPoint(IPAddress.Parse("8.8.8.8"), 65530));
                    var address = ((IPEndPoint)socket.LocalEndPoint).Address;
                    if (!IPAddress.IsLoopback(address) && !address.Equals(IPAddress.Any)) return address;
                }
            }
            catch (Exception)
            {
                // no way outside: a network without internet, look at the cards
            }
            try
            {
                foreach (var card in NetworkInterface.GetAllNetworkInterfaces())
                {
                    if (card.OperationalStatus != OperationalStatus.Up || card.NetworkInterfaceType == NetworkInterfaceType.Loopback) continue;
                    foreach (var info in card.GetIPProperties().UnicastAddresses)
                        if (info.Address.AddressFamily == AddressFamily.InterNetwork) return info.Address;
                }
            }
            catch (Exception)
            {
                // some phones do not tell
            }
            return null;
        }
    }
}
