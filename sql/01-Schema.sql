-- WarehouseX baseline schema.
-- This schema matches the Entity Framework Core SQLite model used to create
-- the unoptimized baseline database. Primary keys are present. No secondary
-- indexes are defined at this stage.

CREATE TABLE "Products" (
    "ProductID" INTEGER NOT NULL CONSTRAINT "PK_Products" PRIMARY KEY,
    "ProductName" TEXT NOT NULL,
    "Category" TEXT NOT NULL,
    "Stock" INTEGER NOT NULL,
    "Price" TEXT NOT NULL
);

CREATE TABLE "Orders" (
    "OrderID" INTEGER NOT NULL CONSTRAINT "PK_Orders" PRIMARY KEY,
    "ProductID" INTEGER NOT NULL,
    "Quantity" INTEGER NOT NULL,
    CONSTRAINT "FK_Orders_Products_ProductID" FOREIGN KEY ("ProductID") REFERENCES "Products" ("ProductID") ON DELETE RESTRICT
);
