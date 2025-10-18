using NKDT_Server;
using ServerNKDT;
using System;
using System.Diagnostics;
using System.Net;
using System.Net.Sockets;
using System.Text;
using System.Threading.Tasks;

// --- Bắt đầu chương trình ---
Console.WriteLine("Khoi dong server...");

// Tạo và cấu hình server
TCPServer server = new TCPServer(5555);
server.DataReceived += (client, data, dataLen) =>
{
    // Chỉ cần gọi hàm xử lý trung tâm, giữ cho sự kiện này gọn gàng
    HandleIncomingData(client, data, dataLen);
};
// Sau khi start server:
Task.Run(() => CommandListenerLoop());
// Bắt đầu server bất đồng bộ
await server.Start();
Console.WriteLine("Server da khoi dong tren cong 8888. Go 'clear' de xoa man hinh, hoac 'exit' de dung.");

// Vòng lặp chính để nhận lệnh từ Console (thay thế cho luồng riêng)
static void CommandListenerLoop()
{
    while (true)
    {
        Console.Write("> "); // Hiện dấu nhắc
        string? input = Console.ReadLine();

        if (string.IsNullOrWhiteSpace(input))
            continue;

        switch (input.Trim().ToLower())
        {
            case "clear":
                Console.Clear();
                break;
            case "exit":
                Console.WriteLine("Dang dung server...");
                Environment.Exit(0);
                break;
            default:
                Console.WriteLine($"Lenh khong hop le: {input}");
                break;
        }
    }
}

// Dừng server một cách an toàn
server.Stop();
Console.WriteLine("Server da dung.");


// --- HÀM XỬ LÝ DỮ LIỆU ---
// Hàm này có thể nằm trong class Program hoặc được khai báo là static
static void HandleIncomingData(TcpClient client, byte[] buffer, int bytesRead)
{
    // Tạo một mảng chỉ chứa dữ liệu thực sự nhận được
    byte[] receivedData = new byte[bytesRead];
    Buffer.BlockCopy(buffer, 0, receivedData, 0, bytesRead);

    // Chuyển vài byte đầu thành chuỗi để kiểm tra xem có phải là HTTP không
    string startOfData = Encoding.ASCII.GetString(receivedData, 0, Math.Min(receivedData.Length, 10));

    if (startOfData.StartsWith("POST ") || startOfData.StartsWith("GET ") || startOfData.StartsWith("PUT "))
    {
        // === XỬ LÝ NHƯ HTTP/JSON ===
        Console.WriteLine("Phat hien yeu cau HTTP/JSON.");
        string rawRequest = Encoding.UTF8.GetString(receivedData);
        jsonProcess.HandleHttpRequest(rawRequest, client.GetStream());
    }
    else
    {
        // === XỬ LÝ NHƯ BẢN TIN NHỊ PHÂN ===
        Console.WriteLine("Phat hien ban tin nhi phan (binary).");

        // Giả sử nkdtProcessing là phương thức static
        byte[] responseData = NKDT.nkdtProcessing(receivedData);

        if (responseData != null && responseData.Length > 0)
        {
            try
            {
                client.GetStream().Write(responseData, 0, responseData.Length);
            }
            catch (Exception ex)
            {
                Console.WriteLine($"Loi khi gui phan hoi binary: {ex.Message}");
            }
        }
    }
}