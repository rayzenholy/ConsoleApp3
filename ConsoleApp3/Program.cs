using System;
using System.Collections.Concurrent;
using System.Net;
using System.Net.Sockets;
using System.Text;
using System.Threading.Tasks;

class Program
{
    const int Port = 5000;
    static int secretNumber;
    static bool gameOver = false;

    static ConcurrentBag<TcpClient> clients = new ConcurrentBag<TcpClient>();
    static object lockObj = new object();

    static async Task Main()
    {
        TcpListener listener = new TcpListener(IPAddress.Any, Port);
        listener.Start();
        Console.WriteLine($"Сервер запущено на порту {Port}");

        Random rnd = new Random();
        secretNumber = rnd.Next(1, 101);
        Console.WriteLine($"(DEBUG) Загадане число: {secretNumber}");

        while (!gameOver)
        {
            TcpClient client = await listener.AcceptTcpClientAsync();
            clients.Add(client);
            _ = HandleClientAsync(client);
        }

        listener.Stop();
        Console.WriteLine("Сервер завершив роботу.");
    }

    static async Task HandleClientAsync(TcpClient client)
    {
        string clientInfo = client.Client.RemoteEndPoint?.ToString() ?? "невідомо";
        Console.WriteLine($"Підключився гравець: {clientInfo}");

        try
        {
            var stream = client.GetStream();
            byte[] buffer = new byte[1024];

            while (!gameOver)
            {
                int bytes = await stream.ReadAsync(buffer, 0, buffer.Length);
                if (bytes == 0) break;

                string msg = Encoding.UTF8.GetString(buffer, 0, bytes).Trim();

                if (int.TryParse(msg, out int guess))
                {
                    string response;

                    lock (lockObj)
                    {
                        if (gameOver)
                            return;

                        if (guess < secretNumber)
                            response = "Занадто мало!";
                        else if (guess > secretNumber)
                            response = "Занадто багато!";
                        else
                        {
                            response = "Вгадав!";
                            gameOver = true;

                            // повідомлення всім
                            string winnerMsg = $"Гравець із {clientInfo} переміг!";
                            Broadcast(winnerMsg);
                            Console.WriteLine(winnerMsg);
                        }
                    }

                    byte[] data = Encoding.UTF8.GetBytes(response);
                    await stream.WriteAsync(data, 0, data.Length);
                }
                else
                {
                    byte[] err = Encoding.UTF8.GetBytes("Введіть число!");
                    await stream.WriteAsync(err, 0, err.Length);
                }
            }
        }
        catch
        {
            Console.WriteLine($"Гравець {clientInfo} відключився.");
        }
        finally
        {
            client.Close();
        }
    }

    static void Broadcast(string message)
    {
        byte[] data = Encoding.UTF8.GetBytes(message);
        foreach (var cl in clients)
        {
            try
            {
                var stream = cl.GetStream();
                stream.Write(data, 0, data.Length);
            }
            catch { }
        }
    }
}
