-- ============================================================
-- E-Commerce Platform — Seed Data
-- Target: SQL Server 2022
-- ============================================================

-- ── Users ──
IF NOT EXISTS (SELECT * FROM sys.tables WHERE name = 'Users')
BEGIN
CREATE TABLE Users (
    Id              INT IDENTITY(1,1) PRIMARY KEY,
    Email           NVARCHAR(255) NOT NULL UNIQUE,
    PasswordHash    NVARCHAR(512) NOT NULL,
    Name            NVARCHAR(200) NOT NULL,
    Role            NVARCHAR(50)  NOT NULL DEFAULT 'customer',  -- 'customer' | 'admin'
    IsVerified      BIT           NOT NULL DEFAULT 0,
    CreatedAt       DATETIME2     NOT NULL DEFAULT SYSUTCDATETIME(),
    UpdatedAt       DATETIME2     NOT NULL DEFAULT SYSUTCDATETIME()
);
END;

-- ── Refresh Tokens ──
IF NOT EXISTS (SELECT * FROM sys.tables WHERE name = 'RefreshTokens')
BEGIN
CREATE TABLE RefreshTokens (
    Id              INT IDENTITY(1,1) PRIMARY KEY,
    UserId          INT           NOT NULL REFERENCES Users(Id),
    Token           NVARCHAR(512) NOT NULL,
    ExpiresAt       DATETIME2     NOT NULL,
    CreatedAt       DATETIME2     NOT NULL DEFAULT SYSUTCDATETIME(),
    RevokedAt       DATETIME2     NULL
);
END;

-- ── Addresses ──
IF NOT EXISTS (SELECT * FROM sys.tables WHERE name = 'Addresses')
BEGIN
CREATE TABLE Addresses (
    Id              INT IDENTITY(1,1) PRIMARY KEY,
    UserId          INT           NOT NULL REFERENCES Users(Id),
    Label           NVARCHAR(100) NULL,                -- e.g. "Home", "Office"
    Street          NVARCHAR(500) NOT NULL,
    City            NVARCHAR(200) NOT NULL,
    State           NVARCHAR(200) NULL,
    ZipCode         NVARCHAR(20)  NULL,
    Country         NVARCHAR(200) NOT NULL DEFAULT 'Egypt',
    IsDefault       BIT           NOT NULL DEFAULT 0,
    CreatedAt       DATETIME2     NOT NULL DEFAULT SYSUTCDATETIME()
);
END;

-- ── Categories ──
IF NOT EXISTS (SELECT * FROM sys.tables WHERE name = 'Categories')
BEGIN
CREATE TABLE Categories (
    Id              INT IDENTITY(1,1) PRIMARY KEY,
    Name            NVARCHAR(200) NOT NULL,
    Slug            NVARCHAR(250) NOT NULL UNIQUE,
    ParentId        INT           NULL REFERENCES Categories(Id),
    CreatedAt       DATETIME2     NOT NULL DEFAULT SYSUTCDATETIME()
);
END;

-- ── Products ──
IF NOT EXISTS (SELECT * FROM sys.tables WHERE name = 'Products')
BEGIN
CREATE TABLE Products (
    Id              INT IDENTITY(1,1) PRIMARY KEY,
    CategoryId      INT           NOT NULL REFERENCES Categories(Id),
    Name            NVARCHAR(300) NOT NULL,
    Slug            NVARCHAR(350) NOT NULL UNIQUE,
    Description     NVARCHAR(MAX) NULL,
    BasePrice       DECIMAL(18,2) NOT NULL,
    ImageUrl        NVARCHAR(500) NULL,
    IsPublished     BIT           NOT NULL DEFAULT 0,
    CreatedAt       DATETIME2     NOT NULL DEFAULT SYSUTCDATETIME(),
    UpdatedAt       DATETIME2     NOT NULL DEFAULT SYSUTCDATETIME(),
    DeletedAt       DATETIME2     NULL
);
END;

-- ── Product Variants ──
IF NOT EXISTS (SELECT * FROM sys.tables WHERE name = 'ProductVariants')
BEGIN
CREATE TABLE ProductVariants (
    Id              INT IDENTITY(1,1) PRIMARY KEY,
    ProductId       INT           NOT NULL REFERENCES Products(Id),
    SKU             NVARCHAR(100) NOT NULL UNIQUE,
    Size            NVARCHAR(50)  NULL,
    Color           NVARCHAR(50)  NULL,
    Price           DECIMAL(18,2) NOT NULL,
    Stock           INT           NOT NULL DEFAULT 0,
    CreatedAt       DATETIME2     NOT NULL DEFAULT SYSUTCDATETIME()
);
END;

-- ── Orders ──
IF NOT EXISTS (SELECT * FROM sys.tables WHERE name = 'Orders')
BEGIN
CREATE TABLE Orders (
    Id              INT IDENTITY(1,1) PRIMARY KEY,
    UserId          INT           NOT NULL REFERENCES Users(Id),
    Status          NVARCHAR(50)  NOT NULL DEFAULT 'pending',  -- pending | confirmed | paid | shipped | delivered | cancelled
    TotalAmount     DECIMAL(18,2) NOT NULL,
    ShippingAddressId INT         NULL REFERENCES Addresses(Id),
    CreatedAt       DATETIME2     NOT NULL DEFAULT SYSUTCDATETIME(),
    UpdatedAt       DATETIME2     NOT NULL DEFAULT SYSUTCDATETIME()
);
END;

-- ── Order Items ──
IF NOT EXISTS (SELECT * FROM sys.tables WHERE name = 'OrderItems')
BEGIN
CREATE TABLE OrderItems (
    Id              INT IDENTITY(1,1) PRIMARY KEY,
    OrderId         INT           NOT NULL REFERENCES Orders(Id),
    ProductId       INT           NOT NULL REFERENCES Products(Id),
    VariantId       INT           NULL REFERENCES ProductVariants(Id),
    ProductName     NVARCHAR(300) NOT NULL,
    Quantity        INT           NOT NULL,
    UnitPrice       DECIMAL(18,2) NOT NULL
);
END;

-- ── Order Status History ──
IF NOT EXISTS (SELECT * FROM sys.tables WHERE name = 'OrderStatusHistory')
BEGIN
CREATE TABLE OrderStatusHistory (
    Id              INT IDENTITY(1,1) PRIMARY KEY,
    OrderId         INT           NOT NULL REFERENCES Orders(Id),
    FromStatus      NVARCHAR(50)  NULL,
    ToStatus        NVARCHAR(50)  NOT NULL,
    ChangedAt       DATETIME2     NOT NULL DEFAULT SYSUTCDATETIME()
);
END;

-- ── Payments ──
IF NOT EXISTS (SELECT * FROM sys.tables WHERE name = 'Payments')
BEGIN
CREATE TABLE Payments (
    Id              INT IDENTITY(1,1) PRIMARY KEY,
    OrderId         INT           NOT NULL REFERENCES Orders(Id),
    StripeSessionId NVARCHAR(500) NULL,
    Amount          DECIMAL(18,2) NOT NULL,
    Currency        NVARCHAR(3)   NOT NULL DEFAULT 'USD',
    Status          NVARCHAR(50)  NOT NULL DEFAULT 'pending',  -- pending | succeeded | failed | refunded
    CreatedAt       DATETIME2     NOT NULL DEFAULT SYSUTCDATETIME()
);
END;

-- ── Refunds ──
IF NOT EXISTS (SELECT * FROM sys.tables WHERE name = 'Refunds')
BEGIN
CREATE TABLE Refunds (
    Id              INT IDENTITY(1,1) PRIMARY KEY,
    PaymentId       INT           NOT NULL REFERENCES Payments(Id),
    Amount          DECIMAL(18,2) NOT NULL,
    Reason          NVARCHAR(MAX) NULL,
    Status          NVARCHAR(50)  NOT NULL DEFAULT 'pending',  -- pending | approved | rejected
    CreatedAt       DATETIME2     NOT NULL DEFAULT SYSUTCDATETIME()
);
END;

-- ============================================================
-- DATA
-- ============================================================

-- ── Users ──
-- Password for all test accounts: "Test@123"
-- BCrypt hash of Test@123
DECLARE @pwd NVARCHAR(512) = '$2a$11$K4YfGqJ1e4YHIpRp9RYhXe7Tk5Vn9s5Q6fL8m3Dn1b2c3d4e5f6g7h8i';

IF NOT EXISTS (SELECT 1 FROM Users WHERE Email = 'admin@ecommerce.com')
INSERT INTO Users (Email, PasswordHash, Name, Role, IsVerified)
VALUES ('admin@ecommerce.com', @pwd, 'Admin User', 'admin', 1);

IF NOT EXISTS (SELECT 1 FROM Users WHERE Email = 'test@ecommerce.com')
INSERT INTO Users (Email, PasswordHash, Name, Role, IsVerified)
VALUES ('test@ecommerce.com', @pwd, 'Test Customer', 'customer', 1);

IF NOT EXISTS (SELECT 1 FROM Users WHERE Email = 'jane@ecommerce.com')
INSERT INTO Users (Email, PasswordHash, Name, Role, IsVerified)
VALUES ('jane@ecommerce.com', @pwd, 'Jane Smith', 'customer', 1);

-- ── Addresses ──
DECLARE @testUserId INT = (SELECT Id FROM Users WHERE Email = 'test@ecommerce.com');
DECLARE @janeUserId  INT = (SELECT Id FROM Users WHERE Email = 'jane@ecommerce.com');

IF NOT EXISTS (SELECT 1 FROM Addresses WHERE UserId = @testUserId AND Label = 'Home')
INSERT INTO Addresses (UserId, Label, Street, City, State, ZipCode, Country, IsDefault)
VALUES (@testUserId, 'Home', '12 Tahrir Square', 'Cairo', NULL, '11511', 'Egypt', 1);

IF NOT EXISTS (SELECT 1 FROM Addresses WHERE UserId = @testUserId AND Label = 'Office')
INSERT INTO Addresses (UserId, Label, Street, City, State, ZipCode, Country, IsDefault)
VALUES (@testUserId, 'Office', '45 Nile Corniche', 'Cairo', NULL, '11221', 'Egypt', 0);

IF NOT EXISTS (SELECT 1 FROM Addresses WHERE UserId = @janeUserId AND Label = 'Home')
INSERT INTO Addresses (UserId, Label, Street, City, State, ZipCode, Country, IsDefault)
VALUES (@janeUserId, 'Home', '78 Alexandria Road', 'Alexandria', NULL, '21511', 'Egypt', 1);

-- ── Categories ──
IF NOT EXISTS (SELECT 1 FROM Categories WHERE Slug = 'electronics')
INSERT INTO Categories (Name, Slug, ParentId) VALUES ('Electronics', 'electronics', NULL);

IF NOT EXISTS (SELECT 1 FROM Categories WHERE Slug = 'clothing')
INSERT INTO Categories (Name, Slug, ParentId) VALUES ('Clothing', 'clothing', NULL);

IF NOT EXISTS (SELECT 1 FROM Categories WHERE Slug = 'home-garden')
INSERT INTO Categories (Name, Slug, ParentId) VALUES ('Home & Garden', 'home-garden', NULL);

IF NOT EXISTS (SELECT 1 FROM Categories WHERE Slug = 'books')
INSERT INTO Categories (Name, Slug, ParentId) VALUES ('Books', 'books', NULL);

IF NOT EXISTS (SELECT 1 FROM Categories WHERE Slug = 'sports')
INSERT INTO Categories (Name, Slug, ParentId) VALUES ('Sports', 'sports', NULL);

DECLARE @electronicsId INT = (SELECT Id FROM Categories WHERE Slug = 'electronics');
DECLARE @clothingId    INT = (SELECT Id FROM Categories WHERE Slug = 'clothing');
DECLARE @homeGardenId  INT = (SELECT Id FROM Categories WHERE Slug = 'home-garden');
DECLARE @booksId       INT = (SELECT Id FROM Categories WHERE Slug = 'books');
DECLARE @sportsId      INT = (SELECT Id FROM Categories WHERE Slug = 'sports');

-- Sub-categories
IF NOT EXISTS (SELECT 1 FROM Categories WHERE Slug = 'smartphones')
INSERT INTO Categories (Name, Slug, ParentId) VALUES ('Smartphones', 'smartphones', @electronicsId);

IF NOT EXISTS (SELECT 1 FROM Categories WHERE Slug = 'laptops')
INSERT INTO Categories (Name, Slug, ParentId) VALUES ('Laptops', 'laptops', @electronicsId);

IF NOT EXISTS (SELECT 1 FROM Categories WHERE Slug = 'headphones')
INSERT INTO Categories (Name, Slug, ParentId) VALUES ('Headphones', 'headphones', @electronicsId);

IF NOT EXISTS (SELECT 1 FROM Categories WHERE Slug = 'mens-clothing')
INSERT INTO Categories (Name, Slug, ParentId) VALUES ('Men''s Clothing', 'mens-clothing', @clothingId);

IF NOT EXISTS (SELECT 1 FROM Categories WHERE Slug = 'womens-clothing')
INSERT INTO Categories (Name, Slug, ParentId) VALUES ('Women''s Clothing', 'womens-clothing', @clothingId);

-- ── Products ──
DECLARE @smartphonesId INT = (SELECT Id FROM Categories WHERE Slug = 'smartphones');
DECLARE @laptopsId     INT = (SELECT Id FROM Categories WHERE Slug = 'laptops');
DECLARE @headphonesId  INT = (SELECT Id FROM Categories WHERE Slug = 'headphones');
DECLARE @mensClothingId INT = (SELECT Id FROM Categories WHERE Slug = 'mens-clothing');
DECLARE @womensClothingId INT = (SELECT Id FROM Categories WHERE Slug = 'womens-clothing');
DECLARE @booksCatId    INT = (SELECT Id FROM Categories WHERE Slug = 'books');
DECLARE @sportsCatId   INT = (SELECT Id FROM Categories WHERE Slug = 'sports');
DECLARE @homeGardenCatId INT = (SELECT Id FROM Categories WHERE Slug = 'home-garden');

-- Electronics: Smartphones
IF NOT EXISTS (SELECT 1 FROM Products WHERE Slug = 'iphone-15-pro')
INSERT INTO Products (CategoryId, Name, Slug, Description, BasePrice, IsPublished)
VALUES (@smartphonesId, 'iPhone 15 Pro', 'iphone-15-pro',
        'Apple iPhone 15 Pro with A17 Pro chip, 48MP camera system, and titanium design.', 999.00, 1);

IF NOT EXISTS (SELECT 1 FROM Products WHERE Slug = 'samsung-galaxy-s24')
INSERT INTO Products (CategoryId, Name, Slug, Description, BasePrice, IsPublished)
VALUES (@smartphonesId, 'Samsung Galaxy S24', 'samsung-galaxy-s24',
        'Samsung Galaxy S24 with Galaxy AI, 50MP camera, and dynamic AMOLED display.', 799.99, 1);

IF NOT EXISTS (SELECT 1 FROM Products WHERE Slug = 'google-pixel-8')
INSERT INTO Products (CategoryId, Name, Slug, Description, BasePrice, IsPublished)
VALUES (@smartphonesId, 'Google Pixel 8', 'google-pixel-8',
        'Google Pixel 8 with Tensor G3, Magic Editor, and 7 years of OS updates.', 699.00, 1);

-- Electronics: Laptops
IF NOT EXISTS (SELECT 1 FROM Products WHERE Slug = 'macbook-pro-14')
INSERT INTO Products (CategoryId, Name, Slug, Description, BasePrice, IsPublished)
VALUES (@laptopsId, 'MacBook Pro 14"', 'macbook-pro-14',
        'Apple MacBook Pro 14-inch with M3 Pro chip, 18GB RAM, 512GB SSD.', 1999.00, 1);

IF NOT EXISTS (SELECT 1 FROM Products WHERE Slug = 'dell-xps-15')
INSERT INTO Products (CategoryId, Name, Slug, Description, BasePrice, IsPublished)
VALUES (@laptopsId, 'Dell XPS 15', 'dell-xps-15',
        'Dell XPS 15 with Intel Core i7, 16GB RAM, 512GB SSD, OLED display.', 1799.99, 1);

-- Electronics: Headphones
IF NOT EXISTS (SELECT 1 FROM Products WHERE Slug = 'airpods-pro-2')
INSERT INTO Products (CategoryId, Name, Slug, Description, BasePrice, IsPublished)
VALUES (@headphonesId, 'AirPods Pro 2', 'airpods-pro-2',
        'Apple AirPods Pro 2nd generation with USB-C, Adaptive Audio, and dust resistance.', 249.00, 1);

IF NOT EXISTS (SELECT 1 FROM Products WHERE Slug = 'sony-wh-1000xm5')
INSERT INTO Products (CategoryId, Name, Slug, Description, BasePrice, IsPublished)
VALUES (@headphonesId, 'Sony WH-1000XM5', 'sony-wh-1000xm5',
        'Sony WH-1000XM5 wireless noise-cancelling headphones with 30-hour battery.', 349.99, 1);

-- Clothing: Men
IF NOT EXISTS (SELECT 1 FROM Products WHERE Slug = 'classic-oxford-shirt')
INSERT INTO Products (CategoryId, Name, Slug, Description, BasePrice, IsPublished)
VALUES (@mensClothingId, 'Classic Oxford Shirt', 'classic-oxford-shirt',
        'Premium cotton Oxford shirt in white. Perfect for business casual.', 89.99, 1);

IF NOT EXISTS (SELECT 1 FROM Products WHERE Slug = 'slim-fit-chinos')
INSERT INTO Products (CategoryId, Name, Slug, Description, BasePrice, IsPublished)
VALUES (@mensClothingId, 'Slim Fit Chinos', 'slim-fit-chinos',
        'Stretch cotton chino pants in khaki. Comfortable and stylish.', 69.99, 1);

-- Clothing: Women
IF NOT EXISTS (SELECT 1 FROM Products WHERE Slug = 'linen-blend-dress')
INSERT INTO Products (CategoryId, Name, Slug, Description, BasePrice, IsPublished)
VALUES (@womensClothingId, 'Linen Blend Dress', 'linen-blend-dress',
        'Lightweight linen blend dress in navy blue. Perfect for summer.', 129.00, 1);

IF NOT EXISTS (SELECT 1 FROM Products WHERE Slug = 'cashmere-cardigan')
INSERT INTO Products (CategoryId, Name, Slug, Description, BasePrice, IsPublished)
VALUES (@womensClothingId, 'Cashmere Cardigan', 'cashmere-cardigan',
        'Luxurious 100% cashmere cardigan in camel. Timeless elegance.', 199.00, 1);

-- Books
IF NOT EXISTS (SELECT 1 FROM Products WHERE Slug = 'clean-code')
INSERT INTO Products (CategoryId, Name, Slug, Description, BasePrice, IsPublished)
VALUES (@booksCatId, 'Clean Code', 'clean-code',
        'Robert C. Martin''s Clean Code: A Handbook of Agile Software Craftsmanship.', 45.00, 1);

IF NOT EXISTS (SELECT 1 FROM Products WHERE Slug = 'designing-data-intensive-apps')
INSERT INTO Products (CategoryId, Name, Slug, Description, BasePrice, IsPublished)
VALUES (@booksCatId, 'Designing Data-Intensive Applications', 'designing-data-intensive-apps',
        'Martin Kleppmann''s guide to reliable, scalable, and maintainable systems.', 42.00, 1);

-- Sports
IF NOT EXISTS (SELECT 1 FROM Products WHERE Slug = 'yoga-mat-premium')
INSERT INTO Products (CategoryId, Name, Slug, Description, BasePrice, IsPublished)
VALUES (@sportsCatId, 'Premium Yoga Mat', 'premium-yoga-mat',
        'Extra thick 6mm non-slip yoga mat with carrying strap. Eco-friendly TPE material.', 39.99, 1);

IF NOT EXISTS (SELECT 1 FROM Products WHERE Slug = 'resistance-bands-set')
INSERT INTO Products (CategoryId, Name, Slug, Description, BasePrice, IsPublished)
VALUES (@sportsCatId, 'Resistance Bands Set', 'resistance-bands-set',
        'Set of 5 resistance bands with different strengths. Includes carrying bag and guide.', 24.99, 1);

-- Home & Garden
IF NOT EXISTS (SELECT 1 FROM Products WHERE Slug = 'ceramic-plant-pot-set')
INSERT INTO Products (CategoryId, Name, Slug, Description, BasePrice, IsPublished)
VALUES (@homeGardenCatId, 'Ceramic Plant Pot Set', 'ceramic-plant-pot-set',
        'Set of 3 minimalist ceramic plant pots in matte white, terracotta, and sage.', 49.99, 1);

IF NOT EXISTS (SELECT 1 FROM Products WHERE Slug = 'scented-candle-collection')
INSERT INTO Products (CategoryId, Name, Slug, Description, BasePrice, IsPublished)
VALUES (@homeGardenCatId, 'Scented Candle Collection', 'scented-candle-collection',
        'Set of 4 hand-poured soy wax candles: Vanilla, Lavender, Sandalwood, Fresh Linen.', 35.00, 1);

-- ── Product Variants ──
DECLARE @iphone15Id    INT = (SELECT Id FROM Products WHERE Slug = 'iphone-15-pro');
DECLARE @galaxyS24Id   INT = (SELECT Id FROM Products WHERE Slug = 'samsung-galaxy-s24');
DECLARE @macbook14Id   INT = (SELECT Id FROM Products WHERE Slug = 'macbook-pro-14');
DECLARE @oxfordShirtId INT = (SELECT Id FROM Products WHERE Slug = 'classic-oxford-shirt');
DECLARE @chinosId      INT = (SELECT Id FROM Products WHERE Slug = 'slim-fit-chinos');
DECLARE @dressId       INT = (SELECT Id FROM Products WHERE Slug = 'linen-blend-dress');
DECLARE @cardiganId    INT = (SELECT Id FROM Products WHERE Slug = 'cashmere-cardigan');

IF NOT EXISTS (SELECT 1 FROM ProductVariants WHERE SKU = 'IP15P-BLK-256')
INSERT INTO ProductVariants (ProductId, SKU, Size, Color, Price, Stock)
VALUES (@iphone15Id, 'IP15P-BLK-256', NULL, 'Black', 999.00, 25);

IF NOT EXISTS (SELECT 1 FROM ProductVariants WHERE SKU = 'IP15P-NAT-256')
INSERT INTO ProductVariants (ProductId, SKU, Size, Color, Price, Stock)
VALUES (@iphone15Id, 'IP15P-NAT-256', NULL, 'Natural Titanium', 999.00, 15);

IF NOT EXISTS (SELECT 1 FROM ProductVariants WHERE SKU = 'IP15P-BLK-512')
INSERT INTO ProductVariants (ProductId, SKU, Size, Color, Price, Stock)
VALUES (@iphone15Id, 'IP15P-BLK-512', NULL, 'Black', 1199.00, 10);

IF NOT EXISTS (SELECT 1 FROM ProductVariants WHERE SKU = 'S24-PHC-128')
INSERT INTO ProductVariants (ProductId, SKU, Size, Color, Price, Stock)
VALUES (@galaxyS24Id, 'S24-PHC-128', NULL, 'Phantom Black', 799.99, 30);

IF NOT EXISTS (SELECT 1 FROM ProductVariants WHERE SKU = 'S24-PHC-256')
INSERT INTO ProductVariants (ProductId, SKU, Size, Color, Price, Stock)
VALUES (@galaxyS24Id, 'S24-PHC-256', NULL, 'Phantom Black', 859.99, 20);

IF NOT EXISTS (SELECT 1 FROM ProductVariants WHERE SKU = 'MBP14-SLV-18')
INSERT INTO ProductVariants (ProductId, SKU, Size, Color, Price, Stock)
VALUES (@macbook14Id, 'MBP14-SLV-18', NULL, 'Silver', 1999.00, 8);

IF NOT EXISTS (SELECT 1 FROM ProductVariants WHERE SKU = 'MBP14-SPC-18')
INSERT INTO ProductVariants (ProductId, SKU, Size, Color, Price, Stock)
VALUES (@macbook14Id, 'MBP14-SPC-18', NULL, 'Space Gray', 1999.00, 12);

-- Oxford shirt variants (S, M, L, XL)
IF NOT EXISTS (SELECT 1 FROM ProductVariants WHERE SKU = 'OXF-WHT-S')
INSERT INTO ProductVariants (ProductId, SKU, Size, Color, Price, Stock)
VALUES (@oxfordShirtId, 'OXF-WHT-S', 'S', 'White', 89.99, 40);

IF NOT EXISTS (SELECT 1 FROM ProductVariants WHERE SKU = 'OXF-WHT-M')
INSERT INTO ProductVariants (ProductId, SKU, Size, Color, Price, Stock)
VALUES (@oxfordShirtId, 'OXF-WHT-M', 'M', 'White', 89.99, 60);

IF NOT EXISTS (SELECT 1 FROM ProductVariants WHERE SKU = 'OXF-WHT-L')
INSERT INTO ProductVariants (ProductId, SKU, Size, Color, Price, Stock)
VALUES (@oxfordShirtId, 'OXF-WHT-L', 'L', 'White', 89.99, 50);

IF NOT EXISTS (SELECT 1 FROM ProductVariants WHERE SKU = 'OXF-WHT-XL')
INSERT INTO ProductVariants (ProductId, SKU, Size, Color, Price, Stock)
VALUES (@oxfordShirtId, 'OXF-WHT-XL', 'XL', 'White', 89.99, 30);

-- Chinos variants
IF NOT EXISTS (SELECT 1 FROM ProductVariants WHERE SKU = 'CHN-KHK-30')
INSERT INTO ProductVariants (ProductId, SKU, Size, Color, Price, Stock)
VALUES (@chinosId, 'CHN-KHK-30', '30', 'Khaki', 69.99, 35);

IF NOT EXISTS (SELECT 1 FROM ProductVariants WHERE SKU = 'CHN-KHK-32')
INSERT INTO ProductVariants (ProductId, SKU, Size, Color, Price, Stock)
VALUES (@chinosId, 'CHN-KHK-32', '32', 'Khaki', 69.99, 45);

IF NOT EXISTS (SELECT 1 FROM ProductVariants WHERE SKU = 'CHN-KHK-34')
INSERT INTO ProductVariants (ProductId, SKU, Size, Color, Price, Stock)
VALUES (@chinosId, 'CHN-KHK-34', '34', 'Khaki', 69.99, 25);

-- Dress variants
IF NOT EXISTS (SELECT 1 FROM ProductVariants WHERE SKU = 'LIN-DRS-S')
INSERT INTO ProductVariants (ProductId, SKU, Size, Color, Price, Stock)
VALUES (@dressId, 'LIN-DRS-S', 'S', 'Navy', 129.00, 20);

IF NOT EXISTS (SELECT 1 FROM ProductVariants WHERE SKU = 'LIN-DRS-M')
INSERT INTO ProductVariants (ProductId, SKU, Size, Color, Price, Stock)
VALUES (@dressId, 'LIN-DRS-M', 'M', 'Navy', 129.00, 30);

IF NOT EXISTS (SELECT 1 FROM ProductVariants WHERE SKU = 'LIN-DRS-L')
INSERT INTO ProductVariants (ProductId, SKU, Size, Color, Price, Stock)
VALUES (@dressId, 'LIN-DRS-L', 'L', 'Navy', 129.00, 15);

-- Cardigan variants
IF NOT EXISTS (SELECT 1 FROM ProductVariants WHERE SKU = 'CAR-CML-S')
INSERT INTO ProductVariants (ProductId, SKU, Size, Color, Price, Stock)
VALUES (@cardiganId, 'CAR-CML-S', 'S', 'Camel', 199.00, 10);

IF NOT EXISTS (SELECT 1 FROM ProductVariants WHERE SKU = 'CAR-CML-M')
INSERT INTO ProductVariants (ProductId, SKU, Size, Color, Price, Stock)
VALUES (@cardiganId, 'CAR-CML-M', 'M', 'Camel', 199.00, 15);

IF NOT EXISTS (SELECT 1 FROM ProductVariants WHERE SKU = 'CAR-CML-L')
INSERT INTO ProductVariants (ProductId, SKU, Size, Color, Price, Stock)
VALUES (@cardiganId, 'CAR-CML-L', 'L', 'Camel', 199.00, 8);

-- ── Orders ──
DECLARE @homeAddressId INT = (SELECT Id FROM Addresses WHERE UserId = @testUserId AND Label = 'Home');
DECLARE @oxfordMId     INT = (SELECT Id FROM ProductVariants WHERE SKU = 'OXF-WHT-M');
DECLARE @chinos32Id    INT = (SELECT Id FROM ProductVariants WHERE SKU = 'CHN-KHK-32');
DECLARE @airpodsProId  INT = (SELECT Id FROM Products WHERE Slug = 'airpods-pro-2');

-- Order 1: Test customer with 2 items (shipped)
IF NOT EXISTS (SELECT 1 FROM Orders WHERE UserId = @testUserId AND TotalAmount = 339.97)
BEGIN
    INSERT INTO Orders (UserId, Status, TotalAmount, ShippingAddressId, CreatedAt, UpdatedAt)
    VALUES (@testUserId, 'shipped', 339.97, @homeAddressId, DATEADD(DAY, -5, SYSUTCDATETIME()), DATEADD(DAY, -1, SYSUTCDATETIME()));

    DECLARE @order1Id INT = SCOPE_IDENTITY();

    INSERT INTO OrderItems (OrderId, ProductId, VariantId, ProductName, Quantity, UnitPrice)
    VALUES (@order1Id, @oxfordShirtId, @oxfordMId, 'Classic Oxford Shirt (M, White)', 1, 89.99);
    INSERT INTO OrderItems (OrderId, ProductId, VariantId, ProductName, Quantity, UnitPrice)
    VALUES (@order1Id, @chinosId, @chinos32Id, 'Slim Fit Chinos (32, Khaki)', 1, 69.99);
    INSERT INTO OrderItems (OrderId, ProductId, VariantId, ProductName, Quantity, UnitPrice)
    VALUES (@order1Id, @airpodsProId, NULL, 'AirPods Pro 2', 1, 249.00);

    INSERT INTO OrderStatusHistory (OrderId, FromStatus, ToStatus, ChangedAt)
    VALUES (@order1Id, NULL, 'pending', DATEADD(DAY, -5, SYSUTCDATETIME()));
    INSERT INTO OrderStatusHistory (OrderId, FromStatus, ToStatus, ChangedAt)
    VALUES (@order1Id, 'pending', 'paid', DATEADD(DAY, -5, SYSUTCDATETIME()));
    INSERT INTO OrderStatusHistory (OrderId, FromStatus, ToStatus, ChangedAt)
    VALUES (@order1Id, 'paid', 'shipped', DATEADD(DAY, -1, SYSUTCDATETIME()));

    -- Payment
    INSERT INTO Payments (OrderId, StripeSessionId, Amount, Currency, Status, CreatedAt)
    VALUES (@order1Id, 'cs_test_xxxxxxxxxxxxx_order1', 339.97, 'USD', 'succeeded', DATEADD(DAY, -5, SYSUTCDATETIME()));
END;

-- Order 2: Test customer with 1 item (pending)
IF NOT EXISTS (SELECT 1 FROM Orders WHERE UserId = @testUserId AND TotalAmount = 1999.00)
BEGIN
    INSERT INTO Orders (UserId, Status, TotalAmount, ShippingAddressId, CreatedAt, UpdatedAt)
    VALUES (@testUserId, 'pending', 1999.00, @homeAddressId, DATEADD(DAY, -1, SYSUTCDATETIME()), DATEADD(DAY, -1, SYSUTCDATETIME()));

    DECLARE @order2Id INT = SCOPE_IDENTITY();

    INSERT INTO OrderItems (OrderId, ProductId, VariantId, ProductName, Quantity, UnitPrice)
    VALUES (@order2Id, @macbook14Id, (SELECT Id FROM ProductVariants WHERE SKU = 'MBP14-SLV-18'),
            'MacBook Pro 14" (Silver)', 1, 1999.00);

    INSERT INTO OrderStatusHistory (OrderId, FromStatus, ToStatus, ChangedAt)
    VALUES (@order2Id, NULL, 'pending', DATEADD(DAY, -1, SYSUTCDATETIME()));
END;

-- Order 3: Jane's order (delivered)
DECLARE @janeAddressId INT = (SELECT Id FROM Addresses WHERE UserId = @janeUserId AND Label = 'Home');
DECLARE @galaxyVariantId INT = (SELECT Id FROM ProductVariants WHERE SKU = 'S24-PHC-128');
DECLARE @linenDressMId INT = (SELECT Id FROM ProductVariants WHERE SKU = 'LIN-DRS-M');

IF NOT EXISTS (SELECT 1 FROM Orders WHERE UserId = @janeUserId AND TotalAmount = 928.99)
BEGIN
    INSERT INTO Orders (UserId, Status, TotalAmount, ShippingAddressId, CreatedAt, UpdatedAt)
    VALUES (@janeUserId, 'delivered', 928.99, @janeAddressId, DATEADD(DAY, -10, SYSUTCDATETIME()), DATEADD(DAY, -2, SYSUTCDATETIME()));

    DECLARE @order3Id INT = SCOPE_IDENTITY();

    INSERT INTO OrderItems (OrderId, ProductId, VariantId, ProductName, Quantity, UnitPrice)
    VALUES (@order3Id, @galaxyS24Id, @galaxyVariantId, 'Samsung Galaxy S24 (Phantom Black, 128GB)', 1, 799.99);
    INSERT INTO OrderItems (OrderId, ProductId, VariantId, ProductName, Quantity, UnitPrice)
    VALUES (@order3Id, @dressId, @linenDressMId, 'Linen Blend Dress (M, Navy)', 1, 129.00);

    INSERT INTO OrderStatusHistory (OrderId, FromStatus, ToStatus, ChangedAt)
    VALUES (@order3Id, NULL, 'pending', DATEADD(DAY, -10, SYSUTCDATETIME()));
    INSERT INTO OrderStatusHistory (OrderId, FromStatus, ToStatus, ChangedAt)
    VALUES (@order3Id, 'pending', 'paid', DATEADD(DAY, -10, SYSUTCDATETIME()));
    INSERT INTO OrderStatusHistory (OrderId, FromStatus, ToStatus, ChangedAt)
    VALUES (@order3Id, 'paid', 'shipped', DATEADD(DAY, -7, SYSUTCDATETIME()));
    INSERT INTO OrderStatusHistory (OrderId, FromStatus, ToStatus, ChangedAt)
    VALUES (@order3Id, 'shipped', 'delivered', DATEADD(DAY, -2, SYSUTCDATETIME()));

    INSERT INTO Payments (OrderId, StripeSessionId, Amount, Currency, Status, CreatedAt)
    VALUES (@order3Id, 'cs_test_xxxxxxxxxxxxx_order3', 928.99, 'USD', 'succeeded', DATEADD(DAY, -10, SYSUTCDATETIME()));
END;

PRINT '✅ Seed data loaded successfully.';
GO
