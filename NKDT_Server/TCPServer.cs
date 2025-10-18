using System;
using System.Collections.Generic;
using System.Linq;
using System.Net;
using System.Net.Sockets;
using System.Text;
using System.Threading;
using System.Net.NetworkInformation;

namespace NKDT_Server
{
    internal class TCPServer
    {
        private TcpListener _listener;
        private bool _isRunning;

        // Event raised when data is received from a client
        public event Action<TcpClient, byte[], int> DataReceived;

        public TCPServer(int port)
        {
            _listener = new TcpListener(IPAddress.Any, port);
        }

        public async Task Start()
        {
            _listener.Start();
            _isRunning = true;

            Console.WriteLine("Server started. Waiting for connections...");

            // Tạo một luồng mới để chạy vòng lặp chờ kết nối từ client
            await Task.Run(async () =>
            {
                while (_isRunning)
                {
                    try
                    {
                        TcpClient client = await _listener.AcceptTcpClientAsync();
                        // Xử lý client trong một luồng mới
                        Task.Run(() => HandleClient(client));
                    }
                    catch (Exception ex)
                    {
                        Console.WriteLine($"Error accepting client: {ex.Message}");
                    }
                }
            });

            //while (_isRunning)
            //{
            //    try
            //    {
            //        TcpClient client = await _listener.AcceptTcpClientAsync();
            //        HandleClient(client);
            //    }
            //    catch (Exception ex)
            //    {
            //        Console.WriteLine($"Error accepting client: {ex.Message}");
            //    }
            //}
        }

        private async void HandleClient(TcpClient client)
        {
            NetworkStream stream = client.GetStream();

            byte[] buffer = new byte[4096];
            while (true)
            {
                try
                {
                    int bytesRead = await stream.ReadAsync(buffer, 0, buffer.Length);
                    if (bytesRead == 0)
                    {
                        // Client disconnected
                        break;
                    }

                    // Raise the DataReceived event with the client and received data
                    DataReceived?.Invoke(client, buffer, bytesRead);
                }
                catch (Exception ex)
                {
                    //Console.WriteLine($"Error reading from client: {ex.Message}");
                    break;
                }
            }

            client.Close();
            //Console.WriteLine("Client disconnected.");
        }

        public void Stop()
        {
            _isRunning = false;
            _listener.Stop();
        }


    }
}
