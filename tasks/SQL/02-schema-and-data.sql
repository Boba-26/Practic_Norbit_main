-- Перед запуском выберите NorbitStore или пустую базу для импорта.
-- XACT_ABORT прекращает выполнение транзакции при ошибке SQL.
SET XACT_ABORT ON;
SET NOCOUNT ON;

-- Импорт предназначен для пустой пользовательской базы.
IF DB_ID() <= 4 OR EXISTS (SELECT 1 FROM sys.tables WHERE is_ms_shipped = 0)
    THROW 50001, N'Выберите пустую пользовательскую базу данных.', 1;

-- Схема и демонстрационные данные устанавливаются целиком в одной транзакции.
BEGIN TRY
    BEGIN TRANSACTION;

    CREATE TABLE dbo.Categories (
        CategoryID int CONSTRAINT PK_Categories PRIMARY KEY,
        Name nvarchar(100) NOT NULL
    );

    CREATE TABLE dbo.Products (
        ProductID int CONSTRAINT PK_Products PRIMARY KEY,
        CategoryID int NOT NULL,
        SKU nvarchar(32) NOT NULL,
        Name nvarchar(100) NOT NULL,
        Price decimal(12, 2) NOT NULL,
        IsActive bit NOT NULL CONSTRAINT DF_Products_IsActive DEFAULT (1),
        CONSTRAINT FK_Products_Categories FOREIGN KEY (CategoryID)
            REFERENCES dbo.Categories (CategoryID),
        CONSTRAINT CK_Products_Price CHECK (Price >= 0)
    );

    -- Артикул уникален отдельно от первичного ключа товара.
    CREATE UNIQUE NONCLUSTERED INDEX UX_Products_SKU ON dbo.Products (SKU);

    CREATE TABLE dbo.Customers (
        CustomerID int CONSTRAINT PK_Customers PRIMARY KEY,
        FullName nvarchar(150) NOT NULL
    );

    CREATE TABLE dbo.Orders (
        OrderID uniqueidentifier NOT NULL CONSTRAINT DF_Orders_OrderID DEFAULT (NEWID()),
        CustomerID int NOT NULL,
        OrderedAt datetime2(0) NOT NULL CONSTRAINT DF_Orders_OrderedAt DEFAULT (SYSDATETIME()),
        CONSTRAINT PK_Orders PRIMARY KEY NONCLUSTERED (OrderID),
        CONSTRAINT FK_Orders_Customers FOREIGN KEY (CustomerID)
            REFERENCES dbo.Customers (CustomerID)
    );

    -- UnitPrice сохраняет цену на момент заказа независимо от текущей цены товара.
    CREATE TABLE dbo.OrderItems (
        OrderID uniqueidentifier NOT NULL,
        ProductID int NOT NULL,
        Quantity int NOT NULL,
        UnitPrice decimal(12, 2) NOT NULL,
        CONSTRAINT PK_OrderItems PRIMARY KEY (OrderID, ProductID),
        CONSTRAINT FK_OrderItems_Orders FOREIGN KEY (OrderID)
            REFERENCES dbo.Orders (OrderID),
        CONSTRAINT FK_OrderItems_Products FOREIGN KEY (ProductID)
            REFERENCES dbo.Products (ProductID),
        CONSTRAINT CK_OrderItems_Quantity CHECK (Quantity > 0),
        CONSTRAINT CK_OrderItems_UnitPrice CHECK (UnitPrice >= 0)
    );

    -- Сначала загружаются справочники, затем строки с внешними ключами.
    INSERT INTO dbo.Categories (CategoryID, Name)
    VALUES (1, N'Аксессуары'), (2, N'Хранение данных'), (3, N'Мониторы');

    INSERT INTO dbo.Products (ProductID, CategoryID, SKU, Name, Price, IsActive)
    VALUES
        (1, 1, N'ACC-001', N'Кабель USB-C', 590.00, 1),
        (2, 1, N'ACC-002', N'USB-хаб', 1490.00, 1),
        (3, 2, N'STD-001', N'Внешний SSD', 6490.00, 1),
        (4, 2, N'STD-002', N'Карта памяти', 890.00, 0),
        (5, 1, N'ACC-003', N'Переходник HDMI', 780.00, 1);

    INSERT INTO dbo.Customers (CustomerID, FullName)
    VALUES (1, N'Анна Волкова'), (2, N'Михаил Орлов'), (3, N'Елена Соколова');

    INSERT INTO dbo.Orders (OrderID, CustomerID, OrderedAt)
    VALUES
        ('B9AB0821-D746-444B-BB6C-427990199B71', 1, '2026-11-12T10:30:00'),
        ('E28A9CBC-9933-4689-8730-F6C72E59FB75', 1, '2026-11-18T16:15:00'),
        ('3F3DFD62-FDE2-4004-BDFE-11893CB29A36', 2, '2026-11-21T11:00:00');

    INSERT INTO dbo.OrderItems (OrderID, ProductID, Quantity, UnitPrice)
    VALUES
        ('B9AB0821-D746-444B-BB6C-427990199B71', 1, 2, 550.00),
        ('B9AB0821-D746-444B-BB6C-427990199B71', 2, 1, 1490.00),
        ('E28A9CBC-9933-4689-8730-F6C72E59FB75', 3, 1, 6290.00),
        ('3F3DFD62-FDE2-4004-BDFE-11893CB29A36', 1, 1, 590.00),
        ('3F3DFD62-FDE2-4004-BDFE-11893CB29A36', 4, 2, 850.00);

    COMMIT TRANSACTION;
END TRY
BEGIN CATCH
    IF XACT_STATE() <> 0
        ROLLBACK TRANSACTION;
    THROW;
END CATCH;
