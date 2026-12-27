CREATE INDEX "IX_Products_Category_ProductID_ProductName" ON "Products" ("Category", "ProductID", "ProductName");
CREATE INDEX "IX_Orders_ProductID_Quantity" ON "Orders" ("ProductID", "Quantity");
