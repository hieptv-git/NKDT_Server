using System;
using System.IO;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;
using System.Net.Sockets;
using System.Diagnostics;
using ServerNKDT;

namespace NKDT_Server
{
    /// <summary>
    /// Cung cấp các công cụ để xử lý một yêu cầu HTTP POST chứa JSON.
    /// Bao gồm phân tích header/body, giải mã JSON, và tạo phản hồi HTTP.
    /// </summary>
    internal static class jsonProcess
    {
        #region Data Models - Lớp chứa dữ liệu

        // Lớp ánh xạ với các trường trong phần body JSON
        public class RequestPayload
        {
            [JsonPropertyName("momsn")]
            public int Momsn { get; set; }

            [JsonPropertyName("data")]
            public string Data { get; set; } // Đây là chuỗi hex chứa bản tin nhị phân

            [JsonPropertyName("serial")]
            public string Serial { get; set; }

            [JsonPropertyName("iridium_latitude")]
            public double IridiumLatitude { get; set; }

            [JsonPropertyName("iridium_longitude")]
            public double IridiumLongitude { get; set; }

            [JsonPropertyName("iridium_cep")]
            public double IridiumCep { get; set; }

            [JsonPropertyName("imei")]
            public string Imei { get; set; }

            [JsonPropertyName("device_type")]
            public string DeviceType { get; set; }

            [JsonPropertyName("transmit_time")]
            public string TransmitTime { get; set; }
        }

        // Lớp tổng hợp chứa thông tin từ cả Header và Body
        public class ExtractedRequestData
        {
            public string UserAgent { get; set; }
            public RequestPayload Payload { get; set; }
        }

        #endregion

        //==================================================================================//
        // 🚀 HÀM CHÍNH - Xử lý toàn bộ yêu cầu từ đầu đến cuối
        //==================================================================================//

        /// <summary>
        /// Xử lý một yêu cầu HTTP POST hoàn chỉnh: phân tích, xử lý dữ liệu, và gửi phản hồi.
        /// </summary>
        /// <param name="rawRequest">Chuỗi dữ liệu thô nhận từ TCP client.</param>
        /// <param name="stream">Luồng mạng để gửi phản hồi lại cho client.</param>
        public static void HandleHttpRequest(string rawRequest, NetworkStream stream)
        {
            // 1. Phân tích yêu cầu để lấy dữ liệu từ header và body
            ExtractedRequestData requestData = ParseHttpRequest(rawRequest);

            if (requestData == null)
            {
                Console.WriteLine("Loi: Phan tich yeu cau HTTP that bai. Gui phan hoi 400 Bad Request.");
                SendHttpResponse(stream, 400, "Bad Request: Invalid HTTP format or JSON body.");
                return;
            }

            // In thông tin đã trích xuất để gỡ lỗi
            Console.WriteLine($"[HTTP Request] User-Agent: {requestData.UserAgent}, IMEI: {requestData.Payload.Imei}");

            // 2. Xử lý dữ liệu nghiệp vụ
            try
            {

                // Sử dụng StringComparison.OrdinalIgnoreCase để không phân biệt chữ hoa/thường
                if (string.Equals(requestData.UserAgent, "IMET_LTE", StringComparison.OrdinalIgnoreCase))
                {
                    // === TRƯỜNG HỢP 1: Phản hồi bằng dữ liệu byte ===
                    Console.WriteLine("User-Agent la 'IMET_LTE'. Xu ly va phan hoi bang byte.");
                    // Chuyển chuỗi hex trong trường "data" thành mảng byte
                    byte[] binaryPayload = Convert.FromHexString(requestData.Payload.Data);

                    // ❗ GỌI HÀM XỬ LÝ BẢN TIN NHỊ PHÂN MÀ BẠN ĐÃ CÓ
                    // Ví dụ:


                    // Gọi hàm xử lý bản tin nhị phân của bạn để lấy kết quả
                    byte[] responseBytes = NKDT.nkdtProcessing(binaryPayload);

                    // Gửi mảng byte phản hồi (dạng thô, không có header HTTP)
                    SendBinaryResponse(stream, responseBytes);
                }
                else if (string.Equals(requestData.UserAgent, "Rock7PushApi", StringComparison.OrdinalIgnoreCase))
                {
                    // === TRƯỜNG HỢP 2: Chỉ phản hồi "200 OK" ===
                    Console.WriteLine("User-Agent la 'Rock7PushApi'. Phan hoi '200 OK'.");
                    SendHttpResponse(stream, 200, "OK");
                    // Chuyển chuỗi hex trong trường "data" thành mảng byte
                    byte[] binaryPayload = Convert.FromHexString(requestData.Payload.Data);
                    // Gọi hàm xử lý bản tin nhị phân của bạn để lấy kết quả
                    byte[] responseBytes = NKDT.nkdtProcessing(binaryPayload);
                }
                else
                {
                    // === TRƯỜNG HỢP KHÁC: Mặc định phản hồi "OK" để xác nhận đã nhận ===
                    Console.WriteLine($"User-Agent '{requestData.UserAgent}' khong co hanh dong dac biet. Phan hoi '200 OK'.");
                    SendHttpResponse(stream, 200, "OK");
                }
                
            }
            catch (Exception ex)
            {
                Console.WriteLine($"Loi khi xu ly du lieu: {ex.Message}");
                SendHttpResponse(stream, 500, "Internal Server Error: Could not process data.");
            }
        }

        #region Private Helper Methods - Các hàm phụ trợ
        /// <summary>
        /// Gửi một phản hồi dạng byte thô (không có header HTTP).
        /// </summary>
        private static void SendBinaryResponse(NetworkStream stream, byte[] data)
        {
            if (stream == null || !stream.CanWrite || data == null || data.Length == 0) return;
            try
            {
                stream.Write(data, 0, data.Length);
                stream.Flush();
                Console.WriteLine($"Da gui {data.Length} bytes phan hoi nhi phan.");
            }
            catch (Exception ex)
            {
                Console.WriteLine($"Khong the gui phan hoi binary: {ex.Message}");
            }
        }

       

        /// <summary>
        /// Phân tích một chuỗi yêu cầu HTTP thô để trích xuất Headers và Body JSON.
        /// </summary>
        private static ExtractedRequestData ParseHttpRequest(string rawRequest)
        {
            if (string.IsNullOrEmpty(rawRequest)) return null;

            var separator = "\r\n\r\n";
            var separatorIndex = rawRequest.IndexOf(separator);
            if (separatorIndex == -1) return null;

            var headerSection = rawRequest.Substring(0, separatorIndex);
            var bodySection = rawRequest.Substring(separatorIndex + separator.Length);

            try
            {
                var result = new ExtractedRequestData
                {
                    UserAgent = GetHeaderValue(headerSection, "User-Agent"),
                    Payload = JsonSerializer.Deserialize<RequestPayload>(bodySection,
                        new JsonSerializerOptions { PropertyNameCaseInsensitive = true })
                };
                return result;
            }
            catch (Exception ex)
            {
                Console.WriteLine($"Loi khi phan tich HTTP: {ex.Message}");
                return null;
            }
        }

        /// <summary>
        /// Gửi một phản hồi HTTP lại cho client.
        /// </summary>
        private static void SendHttpResponse(NetworkStream stream, int statusCode, string message)
        {
            if (stream == null || !stream.CanWrite) return;

            string statusMessage = statusCode == 200 ? "OK" : (statusCode == 400 ? "Bad Request" : "Internal Server Error");
            byte[] bodyBytes = Encoding.UTF8.GetBytes(message);

            string httpResponse = $"HTTP/1.1 {statusCode} {statusMessage}\r\n" +
                                  "Content-Type: text/plain; charset=utf-8\r\n" +
                                  $"Content-Length: {bodyBytes.Length}\r\n" + // Luôn tính trên số byte
                                  "Connection: close\r\n\r\n";

            byte[] headerBytes = Encoding.UTF8.GetBytes(httpResponse);

            try
            {
                stream.Write(headerBytes, 0, headerBytes.Length);
                stream.Write(bodyBytes, 0, bodyBytes.Length);
                stream.Flush();
            }
            catch (Exception ex)
            {
                Console.WriteLine($"Khong the gui phan hoi HTTP: {ex.Message}");
            }
        }

        /// <summary>
        /// Lấy giá trị của một header cụ thể từ chuỗi header.
        /// </summary>
        private static string GetHeaderValue(string headers, string headerName)
        {
            using (var reader = new StringReader(headers))
            {
                string line;
                while ((line = reader.ReadLine()) != null)
                {
                    if (line.StartsWith(headerName + ":", StringComparison.OrdinalIgnoreCase))
                    {
                        return line.Substring(headerName.Length + 1).Trim();
                    }
                }
            }
            return null;
        }

        #endregion
    }
}