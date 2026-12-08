-- Выполняйте в выбранной учебной базе: исходной или восстановленной.
SET XACT_ABORT ON;
SET NOCOUNT ON;

-- 1. Активные товары до 2000 рублей, начиная с самых дорогих.
SELECT SKU, Name, Price
FROM dbo.Products
WHERE IsActive = 1 AND Price <= 2000.00
ORDER BY Price DESC, SKU;

-- 2. Продажи по категориям, включая категории без продаж.
-- DISTINCT исключает повторяющиеся товары после присоединения строк заказов.
SELECT
    c.Name AS CategoryName,
    COUNT(DISTINCT p.ProductID) AS ProductCount,
    -- bigint защищает накопительный итог, COALESCE даёт ноль для категории без продаж.
    COALESCE(SUM(CAST(oi.Quantity AS bigint)), 0) AS UnitsSold,
    COALESCE(SUM(oi.Quantity * oi.UnitPrice), 0.00) AS Revenue
FROM dbo.Categories AS c
LEFT JOIN dbo.Products AS p ON p.CategoryID = c.CategoryID
LEFT JOIN dbo.OrderItems AS oi ON oi.ProductID = p.ProductID
GROUP BY c.CategoryID, c.Name
ORDER BY Revenue DESC, c.Name;

-- 3. LEFT JOIN: все покупатели, в том числе те, у кого нет заказов.
SELECT c.FullName, o.OrderID, o.OrderedAt
FROM dbo.Customers AS c
LEFT JOIN dbo.Orders AS o ON o.CustomerID = c.CustomerID
ORDER BY c.CustomerID, o.OrderedAt;

-- 4. RIGHT JOIN: все товары, включая товары без продаж.
SELECT p.SKU, p.Name, oi.OrderID, oi.Quantity
FROM dbo.OrderItems AS oi
RIGHT JOIN dbo.Products AS p ON p.ProductID = oi.ProductID
ORDER BY p.SKU, oi.OrderID;

-- 5. INNER JOIN: позиции заказов с покупателем, товаром и суммой строки.
SELECT
    o.OrderID,
    o.OrderedAt,
    c.FullName,
    p.Name AS ProductName,
    oi.Quantity,
    oi.UnitPrice,
    oi.Quantity * oi.UnitPrice AS LineTotal
FROM dbo.OrderItems AS oi
INNER JOIN dbo.Orders AS o ON o.OrderID = oi.OrderID
INNER JOIN dbo.Customers AS c ON c.CustomerID = o.CustomerID
INNER JOIN dbo.Products AS p ON p.ProductID = oi.ProductID
ORDER BY o.OrderedAt, p.SKU;

-- 6. INTERSECT: товары, которые покупали и Анна, и Михаил.
SELECT p.SKU, p.Name
FROM dbo.Products AS p
INNER JOIN dbo.OrderItems AS oi ON oi.ProductID = p.ProductID
INNER JOIN dbo.Orders AS o ON o.OrderID = oi.OrderID
-- Сравнение идёт по идентификаторам покупателей из демонстрационных данных.
WHERE o.CustomerID = 1
INTERSECT
SELECT p.SKU, p.Name
FROM dbo.Products AS p
INNER JOIN dbo.OrderItems AS oi ON oi.ProductID = p.ProductID
INNER JOIN dbo.Orders AS o ON o.OrderID = oi.OrderID
WHERE o.CustomerID = 2
ORDER BY SKU;

-- 7. UPDATE и DELETE. OUTPUT показывает затронутые строки, а ROLLBACK
-- возвращает учебные данные в исходное состояние.
BEGIN TRY
    BEGIN TRANSACTION;

    -- OUTPUT получает предыдущую цену из deleted и новую цену из inserted.
    UPDATE dbo.Products
    SET Price = 650.00
    OUTPUT inserted.SKU, deleted.Price AS OldPrice, inserted.Price AS NewPrice
    WHERE SKU = N'ACC-001';

    DELETE FROM dbo.Products
    OUTPUT deleted.SKU, deleted.Name
    WHERE SKU = N'ACC-003';

    ROLLBACK TRANSACTION;
END TRY
BEGIN CATCH
    IF XACT_STATE() <> 0
        ROLLBACK TRANSACTION;
    THROW;
END CATCH;
