-- ============================================================
-- PitchHub — Demo seed data cho phân hệ Staff
-- Cách chạy:
--   sqlcmd -S localhost -E -d SanBongBTL -i seed-data.sql
-- Hoặc mở SSMS và chạy script này trên DB SanBongBTL (đã migrate)
-- ============================================================

USE SanBongBTL;
GO

-- Tránh insert trùng — kiểm tra trước
IF NOT EXISTS (SELECT 1 FROM Users WHERE Email='admin@gmail.com')
BEGIN
    -- Mật khẩu BCrypt của "123456" cho tất cả tài khoản
    DECLARE @Hash NVARCHAR(255) = '$2a$11$UxsR19rD9NTjxnnFjCvzMetlbAQJCdOt1PbFCMGPuI/9wl8.xW3oa';

    -- 1. Tài khoản
    INSERT INTO Users (HoTen, Email, MatKhau, SoDienThoai, VaiTro, NgayTao, IsActive)
    VALUES
    (N'Quan Tri Vien',     'admin@gmail.com', @Hash, '0900000001', 'Admin', SYSDATETIME(), 1),
    (N'Chu San Mau',       'owner@gmail.com', @Hash, '0900000002', 'Owner', SYSDATETIME(), 1),
    (N'Nguoi Dung',        'user@gmail.com',  @Hash, '0900000003', 'User',  SYSDATETIME(), 1),
    (N'Tran Van Hung',     'hung@gmail.com',  @Hash, '0912345001', 'User',  SYSDATETIME(), 1),
    (N'Le Minh Tuan',      'tuan@gmail.com',  @Hash, '0912345002', 'User',  SYSDATETIME(), 1),
    (N'Nguyen Thi Lan',    'lan@gmail.com',   @Hash, '0912345003', 'User',  SYSDATETIME(), 1),
    (N'Pham Duc Anh',      'anh@gmail.com',   @Hash, '0912345004', 'User',  SYSDATETIME(), 1);

    DECLARE @OwnerId INT = (SELECT Id FROM Users WHERE Email='owner@gmail.com');
    INSERT INTO Users (HoTen, Email, MatKhau, SoDienThoai, VaiTro, NgayTao, IsActive, OwnerIdCuaStaff)
    VALUES
    (N'Nhan Vien Demo',    'staff@gmail.com',  @Hash, '0900000004', 'Staff', SYSDATETIME(), 1, @OwnerId),
    (N'Nhan Vien Ca Sang', 'staff2@gmail.com', @Hash, '0900000005', 'Staff', SYSDATETIME(), 1, @OwnerId),
    (N'Nhan Vien Ca Toi',  'staff3@gmail.com', @Hash, '0900000006', 'Staff', SYSDATETIME(), 1, @OwnerId);

    PRINT '✓ Da seed 10 user';
END
ELSE
    PRINT '⚠ User da ton tai - bo qua seed';
GO

-- 2. Sân + khung giờ + dịch vụ
IF NOT EXISTS (SELECT 1 FROM SanBongs WHERE TenSan=N'San Demo So 1')
BEGIN
    DECLARE @OwnerId INT = (SELECT Id FROM Users WHERE Email='owner@gmail.com');
    INSERT INTO SanBongs (TenSan, DiaChi, Quan, ThanhPho, LoaiSan, LoaiCo, MoTa,
                         DanhGiaTrungBinh, Latitude, Longitude,
                         TrangThaiDuyet, OwnerId, TyLeCoc, IsHidden)
    VALUES (N'San Demo So 1', N'123 Cau Giay', N'Cau Giay', N'Ha Noi', '7', N'Nhan tao',
            N'San co dep, da Demo', 0, 21.03, 105.79, 'DaDuyet', @OwnerId, 0.30, 0);
    DECLARE @SanId INT = SCOPE_IDENTITY();

    -- Phân công 3 Staff vào sân
    INSERT INTO StaffSanPhanCong (StaffId, SanBongId)
    SELECT Id, @SanId FROM Users WHERE Email IN ('staff@gmail.com','staff2@gmail.com','staff3@gmail.com');

    -- 7 khung giờ
    INSERT INTO KhungGios (SanBongId, GioBatDau, GioKetThuc, Gia, GiaGioVang, GiaCuoiTuan, LoaiNgay, TrangThai)
    VALUES (@SanId, '06:00', '07:30', 200000, 250000, 280000, 'TatCa', 'Trong'),
           (@SanId, '07:30', '09:00', 210000, 270000, 300000, 'TatCa', 'Trong'),
           (@SanId, '08:00', '09:30', 250000, 300000, 350000, 'TatCa', 'Trong'),
           (@SanId, '10:00', '11:30', 220000, 270000, 300000, 'TatCa', 'Trong'),
           (@SanId, '11:30', '13:00', 230000, 290000, 320000, 'TatCa', 'Trong'),
           (@SanId, '13:00', '14:30', 220000, 280000, 320000, 'TatCa', 'Trong'),
           (@SanId, '14:30', '16:00', 240000, 300000, 340000, 'TatCa', 'Trong'),
           (@SanId, '16:00', '17:30', 260000, 310000, 350000, 'TatCa', 'Trong'),
           (@SanId, '18:30', '20:00', 300000, 400000, 450000, 'TatCa', 'Trong'),
           (@SanId, '20:00', '21:30', 300000, 380000, 420000, 'TatCa', 'Trong');

    -- Danh mục dịch vụ
    INSERT INTO DanhMucDichVu (TenDichVu, MoTa, Icon, IsActive)
    SELECT * FROM (VALUES
        (N'Nuoc suoi',     N'Nuoc 500ml',         N'💧', 1),
        (N'Thue ao',       N'Ao thi dau',         N'👕', 1),
        (N'Khan tam',      N'Khan bong',          N'🧻', 1),
        (N'Bong',          N'Bong da',            N'⚽', 1),
        (N'Trong tai',     N'Thue trong tai',     N'🟨', 1),
        (N'Mi tom',        N'Mi tom 3 mien',      N'🍜', 1),
        (N'Nuoc tang luc', N'Red Bull / Sting',   N'⚡', 1)
    ) AS X(TenDichVu, MoTa, Icon, IsActive)
    WHERE NOT EXISTS (SELECT 1 FROM DanhMucDichVu D WHERE D.TenDichVu = X.TenDichVu);

    -- DichVus của sân
    INSERT INTO DichVus (SanBongId, TenDichVu, Gia, TonKho, DanhMucDichVuId, IsActive)
    SELECT @SanId, T.TenDichVu, T.Gia, T.TonKho, dm.Id, 1
    FROM (VALUES
        (N'Nuoc suoi',      10000, 50),
        (N'Thue ao',        30000, 20),
        (N'Khan tam',       15000, 30),
        (N'Bong',           50000,  8),
        (N'Trong tai',     200000,  3),
        (N'Mi tom',         20000, 40),
        (N'Nuoc tang luc',  25000, 25)
    ) AS T(TenDichVu, Gia, TonKho)
    JOIN DanhMucDichVu dm ON dm.TenDichVu = T.TenDichVu;

    PRINT '✓ Da seed san + khung gio + dich vu';
END
ELSE
    PRINT '⚠ San da ton tai - bo qua';
GO

-- 3. Đơn đặt sân mẫu cho HÔM NAY (đa dạng trạng thái)
IF NOT EXISTS (SELECT 1 FROM DatSans WHERE MaXacNhan='BK-DEMO-001')
BEGIN
    DECLARE @Today DATE = CAST(GETDATE() AS DATE);
    DECLARE @SanId INT = (SELECT Id FROM SanBongs WHERE TenSan=N'San Demo So 1');
    DECLARE @StaffId INT = (SELECT Id FROM Users WHERE Email='staff@gmail.com');

    -- Map mã đơn → email user → giờ → trạng thái
    DECLARE @Don TABLE (MaXN VARCHAR(50), Email VARCHAR(50), Gio CHAR(5), Coc DECIMAL(18,2), Tong DECIMAL(18,2), TT VARCHAR(20));
    INSERT @Don VALUES
        ('BK-0001',     'hung@gmail.com', '06:00',  60000, 200000, 'DaXacNhan'),
        ('BK-DEMO-001', 'user@gmail.com', '08:00',  75000, 250000, 'DaXacNhan'),
        ('BK-0002',     'tuan@gmail.com', '13:00',  66000, 220000, 'HoanThanh'),
        ('BK-0006',     'lan@gmail.com',  '10:00',  66000, 240000, 'HoanThanh'),
        ('BK-0003',     'lan@gmail.com',  '16:00',  78000, 360000, 'DangSuDung'),
        ('BK-0004',     'anh@gmail.com',  '18:30',  90000, 300000, 'DaXacNhan'),
        ('BK-0005',     'user@gmail.com', '20:00',  90000, 300000, 'DaXacNhan'),
        ('BK-0010',     'hung@gmail.com', '07:30',  63000, 210000, 'HoanThanh'),
        ('BK-0011',     'lan@gmail.com',  '11:30',  69000, 230000, 'HoanThanh'),
        ('BK-0012',     'anh@gmail.com',  '14:30',  72000, 290000, 'HoanThanh');

    INSERT INTO DatSans (UserId, KhungGioId, NgayThiDau, TienCoc, TongTien, MaXacNhan, TrangThai, ThoiGianTao, StaffCheckInId, StaffCheckOutId)
    SELECT u.Id, k.Id, @Today, d.Coc, d.Tong, d.MaXN, d.TT, SYSDATETIME(),
           CASE WHEN d.TT IN ('DangSuDung','HoanThanh') THEN @StaffId ELSE NULL END,
           CASE WHEN d.TT = 'HoanThanh' THEN @StaffId ELSE NULL END
    FROM @Don d
    JOIN Users u ON u.Email = d.Email
    JOIN KhungGios k ON k.SanBongId = @SanId
        AND CAST(k.GioBatDau AS TIME) = CAST(d.Gio AS TIME);

    PRINT '✓ Da seed 10 don dat san mau cho hom nay';
END
ELSE
    PRINT '⚠ Don da ton tai - bo qua';
GO

PRINT '================================================';
PRINT 'SEED HOAN TAT. Login bang:';
PRINT '  admin@gmail.com / 123456    (Admin)';
PRINT '  owner@gmail.com / 123456    (Owner)';
PRINT '  staff@gmail.com / 123456    (Staff chinh)';
PRINT '  staff2@gmail.com / 123456   (Ca sang)';
PRINT '  staff3@gmail.com / 123456   (Ca toi)';
PRINT '  user@gmail.com / 123456     (Khach)';
PRINT '================================================';
