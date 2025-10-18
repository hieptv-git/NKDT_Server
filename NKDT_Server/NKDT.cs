using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Runtime.Intrinsics.Arm;
using System.Text;
using System.Threading.Tasks;

namespace ServerNKDT
{
    internal class NKDT
    {



        private const byte CMD_XuatBen = 19;
        private const byte CMD_NhapBen = 21;
        private const byte CMD_HaiTrinh = 22;
        private const byte CMD_ThaLuoi = 23;
        private const byte CMD_ThuLuoi = 24;
        private const byte CMD_NhatKyKhaiThac = 25;
        private const byte CMD_LoaiQuyHiem = 26;
        private const byte CMD_ChuyenTai = 30;
   

        private static byte[] XORKey = {
            0xFB, 0xAF, 0x1D, 0x3C, 0x94, 0x0F, 0xBD, 0x66, 0x95,
            0x90, 0x7A, 0x78, 0xA5, 0x7E, 0xCB, 0x16, 0x4E, 0x84,
            0xE0, 0x4A, 0xC7, 0x89, 0x86, 0x5D, 0xB5, 0xFF, 0x85,
            0x34, 0x9C, 0x0B, 0x30, 0x4B, 0x28, 0x6C, 0x53, 0x26
          };

        private const int XORKeyLen = 36;

        private static void XorDecrypt(byte[] data)
        {
            for (int j = 0; j < XORKeyLen; j++)
                for (int i = 0; i < data.Length; i++)
                    data[i] ^= XORKey[j];
        }

        public static void BanTinViTriVeTinh(byte[] encrypted)
        {
            if (encrypted.Length < 12)
                throw new ArgumentException("Invalid data length (must be 12 bytes)");

            byte[] data = (byte[])encrypted.Clone();
            XorDecrypt(data);

            // === Giải mã từng phần ===
            int cmd = (data[0] >> 5) & 0x07;
            int time24 = ((data[0] & 0x1F) << 19) |
                         (data[1] << 11) |
                         (data[2] << 3) |
                         ((data[3] & 0xE0) >> 5);
            int gps_st = (data[3] >> 4) & 0x01;

            int lat24 = ((data[3] & 0x0F) << 20) |
                        (data[4] << 12) |
                        (data[5] << 4) |
                        ((data[6] & 0xF0) >> 4);

            int lon24 = ((data[6] & 0x0F) << 20) |
                        (data[7] << 12) |
                        (data[8] << 4) |
                        ((data[9] & 0xF0) >> 4);

            int speed7 = ((data[9] & 0x0F) << 3) |
                         ((data[10] & 0xE0) >> 5);

            int dir9 = ((data[10] & 0x1F) << 4) |
                       ((data[11] & 0xF0) >> 4);

            int sos = (data[11] >> 3) & 0x01;
            int pw = (data[11] >> 2) & 0x01;
            int cb = (data[11] >> 1) & 0x01;
            int kt = (data[11] >> 0) & 0x01;

            Console.WriteLine("====== Giải mã compressData ======");
            Console.WriteLine($"CMD        : 0x{cmd:X2}");
            Console.WriteLine($"Time (min) : {time24}  (≈ {time24 * 60} sec)");
            Console.WriteLine($"GPS_ST     : {gps_st}");
            Console.WriteLine($"Latitude   : {lat24}");
            Console.WriteLine($"Longitude  : {lon24}");
            Console.WriteLine($"Speed(knot): {speed7}");
            Console.WriteLine($"Direction  : {dir9}");
            Console.WriteLine($"SOS/PW/CB/KT: {sos}/{pw}/{cb}/{kt}");
            Console.WriteLine($"Data HEX   : {BitConverter.ToString(data)}");
        }

        /// <summary>
        /// Xử lý gói tin NKDT nhận được.
        /// </summary>
        /// <param name="receivedData">Mảng byte chứa toàn bộ gói tin, bao gồm cả CRC.</param>
        /// <returns>Mảng byte phản hồi để gửi cho client.</returns>
        public static byte[] nkdtProcessing(byte[] receivedData)
        {
            var messageHex = BitConverter.ToString(receivedData, 0, receivedData.Length).Replace("-", " ");
            Console.WriteLine($"nkdtProcessing (in Hex): {messageHex}");
            // Kiểm tra sơ bộ gói tin có hợp lệ không (ví dụ: không null và có ít nhất mã lệnh + CRC)
            if (receivedData == null || receivedData.Length < 3)
            {
                // Có thể log lỗi ở đây
                // Trả về một phản hồi lỗi chung nếu gói tin quá ngắn
                Console.WriteLine("gói tin quá ngắn");
                return sendtoClient(receivedData, 0xFF, 1); // Giả sử 0xFF là mã lệnh không hợp lệ
            }

            // Lấy mã lệnh từ byte đầu tiên
            byte commandId = receivedData[0];

            // 1. Kiểm tra CRC trên chính mảng nhận được
            if (checkCRC(receivedData))
            {
                // 2. Phân loại và gọi hàm giải mã tương ứng
                switch (commandId)
                {
                    case CMD_HaiTrinh:
                        GiaiMaBanTinViTri(receivedData);
                        break; // Thoát khỏi switch

                    // Nhóm các case có cùng hành động xử lý
                    case CMD_XuatBen:
                    case CMD_NhapBen:
                    case CMD_ThaLuoi:
                    case CMD_ThuLuoi:
                        GiaiMaBanTinChuyenBien(receivedData); // Tất cả 4 case này đều gọi hàm này
                        break;

                    case CMD_NhatKyKhaiThac:
                        GiaiMaBanTinKhaiThac(receivedData);
                        break;

                    case CMD_LoaiQuyHiem:
                        GiaiMaBanTinLoaiQuyHiem(receivedData);
                        break;

                    case CMD_ChuyenTai:
                        GiaiMaBanTinChuyenTai(receivedData);
                        break;

                    // Các case khác chưa implement
                    default:
                        // Chưa xử lý hoặc không nhận dạng được
                        // Có thể log một thông báo ở đây
                        break;
                }

                Console.WriteLine("Gửi phản hồi thành công (ACK)");
                // 3. Gửi phản hồi thành công (ACK)
                // Chỉ cần một lệnh return ở cuối cho tất cả các trường hợp thành công
                return sendtoClient(receivedData, commandId, 0); // 0 = OK
            }
            else
            {
                Console.WriteLine("Gửi phản hồi lỗi CRC (NAK)");
                byte crc = crc8(receivedData, receivedData.Length-1);
                Console.WriteLine($"CRC (in Hex): {crc:X2}");
                // Gửi phản hồi lỗi CRC (NAK)
                return sendtoClient(receivedData, commandId, 1); // 1 = Lỗi CRC
            }
        }
        public static string nToHC(byte input)
        {
            switch (input)
            {
                case 0: return "khác";
                case 1: return "thả lưới";
                case 2: return "kéo lưới";
                case 3: return "câu";
                default: return "Giá trị không hợp lệ";
            }
        }

        public static string nToTC(byte input)
        {
            switch (input)
            {
                case 0: return "chết";
                case 1: return "sống";
                case 2: return "bị thương";
                default: return "Giá trị không hợp lệ";
            }
        }

        private static void GiaiMaBanTinLoaiQuyHiem(byte[] cmd)
        {
            Console.WriteLine("\r\n-------------------Ban tin Loai Quy Hiem ------------------");
            var hex = BitConverter.ToString(cmd).Replace("-", " ");
            Console.WriteLine($"(Hex): {hex}");

            // Sử dụng một biến cursor (con trỏ) để theo dõi vị trí đọc
            int cursor = 0;

            // Mã lệnh: 1 byte
            byte cmdTyp = cmd[cursor++];
            Console.WriteLine($"CMD: {cmdTyp}");

            // ID tàu: 2 byte
            ushort id = BitConverter.ToUInt16(cmd, cursor);
            Console.WriteLine($"ID: {id}");
            cursor += 2;

            // Chuyển biến: 1 byte
            byte chuyenBien = cmd[cursor++];
            Console.WriteLine($"Chuyen bien: {chuyenBien}");

            // Mẻ lưới: 1 byte
            byte meLuoi = cmd[cursor++];
            Console.WriteLine($"Me luoi: {meLuoi}");

            // Tên loài: 1 byte độ dài + n byte nội dung
            byte tenLoaiLength = cmd[cursor++];
            string tenLoai = Encoding.UTF8.GetString(cmd, cursor, tenLoaiLength); // Dùng UTF8 để hỗ trợ tiếng Việt
            Console.WriteLine($"Ten loai ({tenLoaiLength} ky tu): {tenLoai}");
            cursor += tenLoaiLength;

            // Khối lượng: 1 byte
            byte khoiLuong = cmd[cursor++];
            Console.WriteLine($"Khoi luong: {khoiLuong}");

            // Số lượng: 1 byte
            byte soLuong = cmd[cursor++];
            Console.WriteLine($"So luong: {soLuong}");

            // Kích thước: 1 byte
            byte kichThuoc = cmd[cursor++];
            Console.WriteLine($"Kich thuoc: {kichThuoc}");

            // Công cụ: 1 byte
            byte congCu = cmd[cursor++];
            nToHC(congCu);
            //Console.WriteLine($"Cong cu: {congCu}");

            // Tình trạng: 1 byte
            byte tinhTrang = cmd[cursor++];
            //Console.WriteLine($"Tinh trang: {tinhTrang}");
            nToTC(tinhTrang);

            // Thông tin thêm: 1 byte độ dài + n byte nội dung
            byte thongTinThemLength = cmd[cursor++];
            string thongTinThem = Encoding.UTF8.GetString(cmd, cursor, thongTinThemLength);
            Console.WriteLine($"Thong tin them ({thongTinThemLength} ky tu): {thongTinThem}");
            cursor += thongTinThemLength;

            // CRC: 2 byte cuối cùng (nếu cần đọc)
            // ushort crc = BitConverter.ToUInt16(cmd, cursor);
            // Console.WriteLine($"CRC: {crc}");

            Console.WriteLine("-------------------Ket thuc ban tin------------------\r\n");
        }

        private static void GiaiMaBanTinChuyenTai(byte[] cmd)
        {
            Console.WriteLine("\r\n-------------------Ban tin Chuyen Tai ------------------");
            var hex = BitConverter.ToString(cmd).Replace("-", " ");
            Console.WriteLine($"(Hex): {hex}");

            // Sử dụng một biến cursor (con trỏ) để dễ dàng đọc qua mảng byte
            int cursor = 0;

            // Mã lệnh: 1 byte
            byte cmdTyp = cmd[cursor++];
            Console.WriteLine($"CMD: {cmdTyp}");

            // Timestamp: 4 byte
            // Giải mã thời gian
            Byte4ToDateTime(cmd, out byte d, out byte m, out byte y, out byte h, out byte min, out byte s);
            Console.WriteLine($"Ngay:\t{d}/{m}/{y}\r\nGio:\t{h}:{min}:{s}");
            // Nếu muốn giải mã chi tiết:
            // Byte4ToDateTime(cmd, cursor, out int d, out int m, out int y, out int h, out int min, out int s);
            // Console.WriteLine($"Thoi gian: {d}/{m}/{y} {h}:{min}:{s}");
            cursor += 4;

            // ID tàu: 2 byte
            ushort id = BitConverter.ToUInt16(cmd, cursor);
            Console.WriteLine($"ID: {id}");
            cursor += 2;

            // Chuyển biến: 1 byte
            byte chuyenBien = cmd[cursor++];
            Console.WriteLine($"Chuyen bien: {chuyenBien}");

            // Số đăng ký: 1 byte độ dài + n byte nội dung
            byte soDangKyLength = cmd[cursor++];
            string soDangKy = Encoding.ASCII.GetString(cmd, cursor, soDangKyLength);
            Console.WriteLine($"So Dang Ky ({soDangKyLength} ky tu): {soDangKy}");
            cursor += soDangKyLength;

            // Số giấy phép: 1 byte độ dài + n byte nội dung
            byte soGiayPhepLength = cmd[cursor++];
            string soGiayPhep = Encoding.ASCII.GetString(cmd, cursor, soGiayPhepLength);
            Console.WriteLine($"So Giay Phep ({soGiayPhepLength} ky tu): {soGiayPhep}");
            cursor += soGiayPhepLength;

            // Vĩ độ (Latitude): 4 byte
            From4ByteGPS(ExtractUIntFromByteArray(cmd, cursor), out double lat_dd);
            Console.WriteLine($"Lat: {lat_dd:F6}");
            cursor += 4;

            // Kinh độ (Longitude): 4 byte
            From4ByteGPS(ExtractUIntFromByteArray(cmd, cursor), out double lon_dd);
            Console.WriteLine($"Long: {lon_dd:F6}");
            cursor += 4;

            // Số lượng loài: 1 byte
            byte soLuongLoai = cmd[cursor++];
            Console.WriteLine($"So luong loai: {soLuongLoai}");

            // Vòng lặp để đọc danh sách loài và sản lượng
            for (int i = 0; i < soLuongLoai; i++)
            {
                // Mỗi item gồm: 1 byte Loại + 2 byte Sản lượng
                byte loai = cmd[cursor];
                ushort sanLuong = BitConverter.ToUInt16(cmd, cursor + 1);
                Console.WriteLine($"  -> Item {i + 1}: Loai = {loai}, San Luong = {sanLuong}");
                cursor += 3; // Di chuyển cursor qua 3 byte của item vừa đọc
            }

            // CRC: 2 byte cuối cùng (nếu cần đọc)
            // ushort crc = BitConverter.ToUInt16(cmd, cursor);
            // Console.WriteLine($"CRC: {crc}");

            Console.WriteLine("-------------------Ket thuc ban tin------------------\r\n");
        }

        /// <summary>
        /// 
        /// </summary>
        /// <param name="cmd"></param>
        private static void GiaiMaBanTinKhaiThac(byte[] cmd)
        {
            Console.WriteLine("\r\n-------------------Ban tin Khai Thac ------------------");
            var hex = BitConverter.ToString(cmd).Replace("-", " ");
            Console.WriteLine($"(Hex): {hex}");

            byte cmdTyp = cmd[0];
            Console.WriteLine($"CMD: {cmdTyp}");

            ushort id = (ushort)(cmd[1] | (cmd[2] << 8));
            Console.WriteLine($"ID: {id}");

            byte chuyenBien = cmd[3];
            Console.WriteLine($"Chuyen bien: {chuyenBien}");

            byte me = cmd[4];
            Console.WriteLine($"Me luoi: {me}");

            byte soLoai = cmd[5];
            Console.WriteLine($"So loai: {soLoai}");

            int offset = 6;
            for (int i = 0; i < soLoai; i++)
            {
                byte loai = cmd[offset];
                ushort sanLuong = (ushort)(cmd[offset + 1] | (cmd[offset + 2] << 8));
                Console.WriteLine($"  Loai {loai}, SanLuong = {sanLuong}");
                offset += 3;
            }

            Console.WriteLine("-------------------Ket thuc ban tin------------------\r\n");
        }

        /// <summary>
        /// 
        /// </summary>
        /// <param name="cmd"></param>
        private static void GiaiMaBanTinViTri(byte[] cmd)
        {

            Console.WriteLine("\r\n-------------------Ban tin Vi tri ------------------");

            var messageHex = BitConverter.ToString(cmd, 0, cmd.Length).Replace("-", " ");
            Console.WriteLine($"(in Hex): {messageHex}");
            // Giải mã thời gian
            Byte4ToDateTime(cmd, out byte d, out byte m, out byte y, out byte h, out byte min, out byte s);
            Console.WriteLine($"Ngay:\t{d}/{m}/{y}\r\nGio:\t{h}:{min}:{s}");

            ushort _id = (ushort)((cmd[5]) + (cmd[6] << 8));
            Console.WriteLine($"ID tau {_id}");

            byte chuyenBien = cmd[7];
            Console.WriteLine($"Chuyen bien so: {chuyenBien}");

            // Giải mã float theo little endian
            float lat = BitConverter.ToSingle(cmd, 8);
            float lon = BitConverter.ToSingle(cmd, 12);
            Console.WriteLine($"Lat: {lat:F6}");
            Console.WriteLine($"Long: {lon:F6}");
            //Byte4ToGPS(ExtractUIntFromByteArray(cmd, 8), out double lat_dd);
            //Console.WriteLine($"Lat: {lat_dd}");
            //Byte4ToGPS(ExtractUIntFromByteArray(cmd, 12), out double long_dd);
            //Console.WriteLine($"Long: {long_dd}");

            byte vantoc = cmd[16];
            Console.WriteLine($"Van toc: {vantoc} km/h");

            ushort huong = (ushort)(cmd[17] | (cmd[18] << 8));
            Console.WriteLine($"Huong: {huong}");
            Console.WriteLine("-------------------Ket thuc ban tin------------------\r\n");
        }
        
        /// <summary>
        /// 
        /// </summary>
        /// <param name="cmd"></param>
        private static void GiaiMaBanTinChuyenBien(byte[] cmd)
        {
            Console.WriteLine("\r\n-------------------Ban tin Chuyen Bien ------------------");
            var hex = BitConverter.ToString(cmd).Replace("-", " ");
            Console.WriteLine($"(Hex): {hex}");

            byte cmdTyp = cmd[0];
            switch(cmdTyp)
            {
                case CMD_XuatBen:
                    Console.WriteLine("\r\n-------------------Ban tin Xuat ben ------------------");
                    break;
                case CMD_NhapBen:
                    Console.WriteLine("\r\n-------------------Ban tin Nhap Ben ------------------");
                    break ;
                case CMD_ThaLuoi:
                    Console.WriteLine("\r\n-------------------Ban tin Tha luoi ------------------");
                    break;
                case CMD_ThuLuoi:
                    Console.WriteLine("\r\n-------------------Ban tin Thu luoi ------------------");
                    break;

            }    
            // Giải nén thời gian
            Byte4ToDateTime(cmd, out byte d, out byte m, out byte y, out byte h, out byte min, out byte s);
            Console.WriteLine($"Ngay:\t{d}/{m}/{y}\r\nGio:\t{h}:{min}:{s}");

            ushort id = (ushort)(cmd[5] | (cmd[6] << 8));
            Console.WriteLine($"ID: {id}");

            byte chuyenBien = cmd[7];
            Console.WriteLine($"Chuyen bien: {chuyenBien}");

            // Giải theo loại bản tin
            if (cmdTyp == CMD_XuatBen || cmdTyp == CMD_NhapBen)
            {
                byte maCang = cmd[8];
                Console.WriteLine($"Ma Cang: {maCang}");

            }
            else if (cmdTyp == CMD_ThaLuoi || cmdTyp == CMD_ThuLuoi)
            {
                byte me = cmd[8];
                // Vĩ độ (Latitude): 4 byte
                From4ByteGPS(ExtractUIntFromByteArray(cmd, 9), out double lat_dd);
                Console.WriteLine($"Lat: {lat_dd:F6}");

                // Kinh độ (Longitude): 4 byte
                From4ByteGPS(ExtractUIntFromByteArray(cmd, 13), out double lon_dd);
                Console.WriteLine($"Long: {lon_dd:F6}");


                Console.WriteLine($"Me: {me}");
                Console.WriteLine($"Lat: {lat_dd:F6}");
                Console.WriteLine($"Long: {lon_dd:F6}");
            }

            Console.WriteLine("-------------------Ket thuc ban tin------------------\r\n");
        }
        /*
         * 
         private static void BanTinLoaiQuyHiem(byte[] cmd)
        {
            Console.WriteLine("\r\n-------------------Ban tin Loai quy hiem ------------------");

            string messageHex = BitConverter.ToString(cmd, 0, cmd.Length).Replace("-", " ");
            Console.WriteLine($"(in Hex): {messageHex}");

            Byte4ToDateTime(cmd, out byte d, out byte m, out byte y, out byte h, out byte min, out byte s);
            Console.WriteLine($"Ngay:\t{d}/{m}/{y}\r\nGio:\t{h}:{min}:{s}");

            ushort _id = (ushort)((cmd[5]) + (cmd[6] << 8));
            Console.WriteLine($"ID tau {_id}");
            Console.WriteLine($"Chuyen bien so: {cmd[7]}");
            Console.WriteLine($"Me luoi so {cmd[8]}");

            byte[] nameBytes = new byte[22];
            byte nameLen = cmd[9];
            Buffer.BlockCopy(cmd, 10, nameBytes, 0, nameLen);
            string name = Encoding.UTF8.GetString(nameBytes, 0, Array.IndexOf(nameBytes, (byte)0));
            Console.WriteLine($"Ten loai: {name}");

            Console.WriteLine($"Khoi luong: {cmd[10 + nameLen]}");
            Console.WriteLine($"So luong: {cmd[11 + nameLen]}");
            Console.WriteLine($"Kich thuoc: {cmd[12 + nameLen]}");
            Console.WriteLine($"Hoan canh: {nToHC((byte)(cmd[13 + nameLen]))}");
            Console.WriteLine($"Tinh trang: {nToTC((byte)(cmd[14 + nameLen]))}");

            byte additionalInfoBytesLen = cmd[15 + nameLen];
            byte[] additionalInfoBytes = new byte[additionalInfoBytesLen];
            Buffer.BlockCopy(cmd, 16 + nameLen, additionalInfoBytes, 0, additionalInfoBytesLen);
            string additionalInfo = Encoding.UTF8.GetString(additionalInfoBytes);
            Console.WriteLine($"Thong tin them: {additionalInfo}");

            Console.WriteLine("-------------------Ket thuc ban tin------------------\r\n");
        }

        private static void BanTinNhatKy(byte[] cmd)
        {
            Console.WriteLine("\r\n-------------------Ban tin Nhat ky ------------------");
            var messageHex = BitConverter.ToString(cmd, 0, cmd.Length).Replace("-", " ");
            Console.WriteLine($"(in Hex): {messageHex}");
            //TS
            Byte4ToDateTime(cmd, out byte d, out byte m, out byte y, out byte h, out byte min, out byte s);
            Console.WriteLine($"Ngay:\t{d}/{m}/{y}\r\nGio:\t{h}:{min}:{s}");
            //ID
            ushort _id = (ushort)((cmd[5]) + (cmd[6] << 8));
            Console.WriteLine($"ID tau {_id}");
            //CB
            Console.WriteLine($"Chuyen bien so {cmd[7]}");
            //Me Luoi
            Console.WriteLine($"Me luoi so {cmd[8]}");
            //So loai
            Console.WriteLine($"So loai {cmd[9]}");
            // Loai/SL
            for (int i = 0; i < cmd[9]; i++)
            {
                Console.Write($"Ma loai: {cmd[10 + i * 3]}\t");
                ushort _sl = (ushort)(cmd[11 + i * 3] + (cmd[12 + i * 3] << 8));
                Console.WriteLine($"San luong: {_sl}");
            }

            Console.WriteLine("-------------------Ket thuc ban tin------------------\r\n");
        }

        private static void BanTinChuyenTai(byte[] cmd)
        {
            Console.WriteLine("\r\n-------------------Ban tin Chuyen Tai ------------------");
            var messageHex = BitConverter.ToString(cmd, 0, cmd.Length).Replace("-", " ");
            Console.WriteLine($"(in Hex): {messageHex}");
            int pos = 1;
            //TS
            Byte4ToDateTime(cmd, out byte d, out byte m, out byte y, out byte h, out byte min, out byte s);
            Console.WriteLine($"Ngay:\t{d}/{m}/{y}\r\nGio:\t{h}:{min}:{s}");
            pos += 4;
            //ID
            ushort _id = (ushort)((cmd[5]) + (cmd[6] << 8));
            Console.WriteLine($"ID tau: {_id}");
            //Chuyen bien
            Console.WriteLine($"Chuyen bien: {cmd[7]}");
            //SDK
            pos = 8;
            byte SoDangKyLen = cmd[8];

            pos += 1;
            byte[] a = new byte[SoDangKyLen + 1];
            Buffer.BlockCopy(cmd, 9, a, 0, SoDangKyLen);
            string result = Encoding.UTF8.GetString(a, 0, Array.IndexOf(a, (byte)0));
            Console.WriteLine($"SDK: {result}");
            pos += SoDangKyLen;
            //So Giay phep
            byte SoGiayPhepLen = cmd[pos++];
            Console.WriteLine($"SDK len: {SoGiayPhepLen}");
            if (SoGiayPhepLen > 0)
            {
                a = new byte[SoGiayPhepLen + 1];
                Buffer.BlockCopy(cmd, pos, a, 0, SoGiayPhepLen);
                result = Encoding.UTF8.GetString(a, 0, Array.IndexOf(a, (byte)0));
                Console.WriteLine($"So giay phep: {result}");
                pos += SoGiayPhepLen;
            }

            //Lat
            Byte4ToGPS(ExtractUIntFromByteArray(cmd, pos), out double lat_dd);
            Console.WriteLine($"Lat: {lat_dd}");
            pos += 4;
            //Long
            Byte4ToGPS(ExtractUIntFromByteArray(cmd, pos), out double long_dd);
            Console.WriteLine($"Long: {long_dd}");
            pos += 4;
            //So loai
            int soLoai = cmd[pos++];
            Console.WriteLine($"So loai: {soLoai}");
            // Loai/SL
            for (int i = 0; i < soLoai; i++)
            {
                Console.Write($"Ma loai: {cmd[pos + i * 3]}\t");
                ushort _sl = (ushort)(cmd[pos + 1 + i * 3] + (cmd[pos + 2 + i * 3] << 8));
                Console.WriteLine($"San luong: {_sl}");
            }

            Console.WriteLine("-------------------Ket thuc ban tin------------------\r\n");
        }

        private static void XuatNhapBen(byte[] cmd)
        {
            if (cmd[0] == 21) //1 = đi; 2 = về
            {
                Console.WriteLine("\r\n-------------------Ban tin xuat ben------------------");
            }
            else
            {
                Console.WriteLine("\r\n-------------------Ban tin nhap ben------------------");
            }
            var messageHex = BitConverter.ToString(cmd, 0, cmd.Length).Replace("-", " ");
            Console.WriteLine($"(in Hex): {messageHex}");
            Byte4ToDateTime(cmd, out byte d, out byte m, out byte y, out byte h, out byte min, out byte s);
            Console.WriteLine($"Ngay:\t{d}/{m}/{y}\r\nGio:\t{h}:{min}:{s}");
            ushort _id = (ushort)(cmd[5] + (cmd[6] << 8));
            Console.WriteLine($"ID tau {_id}");
            Console.WriteLine($"Chuyen bien so {cmd[7]}");
            Console.WriteLine($"Ma cang di {cmd[8]}");
            Console.WriteLine("-------------------Ket thuc ban tin------------------\r\n");
        }

        private static void ThaThuLuoi(byte[] cmd)
        {
            if (cmd[0] == 23) //1 = đi; 2 = về
            {
                Console.WriteLine("\r\n-------------------Ban tin tha luoi------------------");
            }
            else if (cmd[0] == 24)
            {
                Console.WriteLine("\r\n-------------------Ban tin thu luoi------------------");
            }
            var messageHex = BitConverter.ToString(cmd, 0, cmd.Length).Replace("-", " ");
            Console.WriteLine($"(in Hex): {messageHex}");
            Byte4ToDateTime(cmd, out byte d, out byte m, out byte y, out byte h, out byte min, out byte s);
            Console.WriteLine($"Ngay:\t{d}/{m}/{y}\r\nGio:\t{h}:{min}:{s}");
            ushort _id = (ushort)(cmd[5] + (cmd[6] << 8));
            Console.WriteLine($"ID tau {_id}");
            Console.WriteLine($"Chuyen bien so {cmd[7]}");
            Console.WriteLine($"Me luoi {cmd[8]}");
            Byte4ToGPS(ExtractUIntFromByteArray(cmd, 9), out double lat_dd);
            Console.WriteLine($"Lat: {lat_dd}");
            Byte4ToGPS(ExtractUIntFromByteArray(cmd, 13), out double long_dd);
            Console.WriteLine($"Long: {long_dd}");

            Console.WriteLine("-------------------Ket thuc ban tin------------------\r\n");
        }
        */
        public static void Byte4ToDateTime(byte[] data, out byte day, out byte month, out byte year, out byte hour, out byte minute, out byte second)
        {
            if (data.Length < 5)
                throw new ArgumentException("The input array must have at least 5 bytes.");

            uint dt = (uint)data[4] << 24 | (uint)data[3] << 16 | (uint)data[2] << 8 | data[1];

            day = (byte)((dt >> 27) & 0b11111);
            month = (byte)((dt >> 23) & 0b1111);
            year = (byte)(((dt >> 17) & 0b111111) + 23);
            hour = (byte)((dt >> 12) & 0b11111);
            minute = (byte)((dt >> 6) & 0b111111);
            second = (byte)(dt & 0b111111);
        }



        //private const ushort POLY = 0x8408;
        private static void dateTimeTo4byte(byte[] cmd)
        {
            DateTime currentDateTime = DateTime.Now;
            uint dt = 0;
            dt = (uint)(currentDateTime.Day & 0b11111) << 27;
            dt |= (uint)(currentDateTime.Month & 0b1111) << 23;
            dt |= (uint)((currentDateTime.Year - 2023) & 0b111111) << 17;
            dt |= (uint)(currentDateTime.Hour & 0b11111) << 12;
            dt |= (uint)(currentDateTime.Minute & 0b111111) << 6;
            dt |= (uint)(currentDateTime.Second & 0b111111);

            //Console.WriteLine($"{currentDateTime.Day}/{currentDateTime.Month}/{currentDateTime.Year}\t{currentDateTime.Second}/{currentDateTime.Minute}/{currentDateTime.Hour}");

            if (cmd.Length < 5)
                return;
            cmd[1] = (byte)(dt & 0x000000FF);
            cmd[2] = (byte)((dt & 0x0000FF00) >> 8);
            cmd[3] = (byte)((dt & 0x00FF0000) >> 16);
            cmd[4] = (byte)((dt & 0xFF000000) >> 24);
            //return dt;
        }

        private static void addCRC(byte[] cmd)
        {
            if (cmd.Length < 3) return;
            ushort crc = Crc16(cmd, (ushort)(cmd.Length - 2));
            cmd[cmd.Length - 2] = (byte)(crc & 0x00FF);
            cmd[cmd.Length - 1] = (byte)((crc & 0xFF00) >> 8);
        }
        /// <summary>
        /// 
        /// </summary>
        /// <param name="cmd"></param>
        /// <param name="data"></param>
        /// <returns></returns>
        private static byte[] sendtoClient(byte[] cmd, params byte[] data)
        {
            byte[] dSend = new byte[data.Length + 9];
            dSend[0] = 2;
            dateTimeTo4byte(dSend);
            Buffer.BlockCopy(cmd, 5, dSend, 5, 2); //ID
            Buffer.BlockCopy(data, 0, dSend, 7, data.Length);
            addCRC(dSend);
            //var messageHex = BitConverter.ToString(dSend, 0, dSend.Length).Replace("-", " ");

            //Console.WriteLine($"Received message (in Hex): {messageHex}");
            return dSend;
        }

        // Hàm tính toán CRC-8
        public static byte crc8(byte[] data, int length)
        {
            byte crc = 0x00;              // Initial value
            const byte polynomial = 0x07; // x^8 + x^2 + x + 1

            for (int i = 0; i < length; i++)
            {
                crc ^= data[i];

                for (int j = 0; j < 8; j++)
                {
                    if ((crc & 0x80) != 0)
                        crc = (byte)((crc << 1) ^ polynomial);
                    else
                        // Nếu bit cao nhất là 0, chỉ dịch trái
                        crc = (byte)(crc << 1);

                    crc &= 0xFF; // đảm bảo luôn 8 bit
                }
            }

            return crc;
        }

        public static ushort Crc16(byte[] data, int length)
        {
            ushort crc = 0xffff;

            for (int i = 0; i < length; i++)
            {
                crc ^= data[i];
                for (int j = 0; j < 8; j++)
                {
                    if ((crc & 0x0001) != 0)
                        //crc = (ushort)((crc >> 1) ^ 0x8408);
                        crc = (ushort)((crc >> 1) ^ 0xA001);
                    else
                        crc >>= 1;
                }
            }

            return crc;
        }


        public static bool checkCRC(byte[] data)
        {

            byte[] newData = new byte[data.Length - 1];
            Buffer.BlockCopy(data, 0, newData, 0, newData.Length);
            //ushort crc = (ushort)((data[data.Length - 1] << 8) + data[data.Length - 2]);
            byte crc = data[data.Length - 1];
            return (crc == crc8(newData, (ushort)newData.Length));
        }

        public static uint ExtractUIntFromByteArray(byte[] data, int startIndex)
        {
            if (startIndex + 3 >= data.Length)
                throw new ArgumentOutOfRangeException("Not enough bytes after startIndex to form a uint.");

            return (uint)(data[startIndex + 3] << 24 | data[startIndex + 2] << 16 | data[startIndex + 1] << 8 | data[startIndex]);
        }
        public static void From4ByteGPS(uint gps_u32, out double gps_dd)
        {
            // Lấy phần degree (byte cao nhất)
            byte deg = (byte)((gps_u32 >> 24) & 0xFF);

            // Lấy phần phút (24 bit thấp)
            uint minPart = gps_u32 & 0x00FFFFFF;

            // Tính phút thật
            double min = (minPart * 60.0) / 1_000_000.0;

            // Đổi sang độ thập phân (decimal degree)
            gps_dd = deg + (min / 60.0);
        }
    }
}
