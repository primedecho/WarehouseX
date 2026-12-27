SELECT p.ProductName, SUM(o.Quantity) AS TotalSold
FROM (
    SELECT ProductID, ProductName
    FROM Products
    WHERE Category = 'Electronics'
) p
JOIN Orders o ON o.ProductID = p.ProductID
GROUP BY p.ProductName
ORDER BY TotalSold DESC;
