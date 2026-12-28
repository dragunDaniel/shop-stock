<p>
  <img src="docs/cover.png" width="100%" alt="Shop stock. What is about to expire, and what to restock. Two of its screens on a phone: the page of the day, and a product with its lots.">
</p>

A website where a small shop sees **what is about to expire and what it has to restock**, from the phone behind the counter.

![.NET 11](https://img.shields.io/badge/.NET-11-ffd42a)
![C#](https://img.shields.io/badge/C%23-ffd42a)
![Blazor](https://img.shields.io/badge/Blazor-ffd42a)
![Entity Framework Core](https://img.shields.io/badge/Entity_Framework_Core-ffd42a)
![SQL Server 2025](https://img.shields.io/badge/SQL_Server-2025-ffd42a)
![xUnit](https://img.shields.io/badge/xUnit-ffd42a)

> [!NOTE]
> The screens are in Spanish, because it is made for shops in Argentina. The code is in English. The products in the pictures are examples.

## See it work

A yogurt expired yesterday. Someone throws those three units away, writes that none are left, and the lot disappears from the page of the day.

<p align="center">
  <picture>
    <source media="(prefers-reduced-motion: reduce)" srcset="docs/today.png">
    <img src="docs/demo.gif" width="300" alt="Recording on a phone: the page of the day with an expired yogurt, its lots, the units left set to zero, and the page of the day without it">
  </picture>
  <img src="docs/products-dark.png" width="300" alt="The list of products on a phone, in dark mode, with the units left and the next expiry date of each one">
</p>

## How it works

The shop adds its products, each with a minimum of units. Each product has lots: the units that expire on the same day.

```mermaid
erDiagram
    PRODUCT ||--o{ LOT : has
    PRODUCT {
        string Name
        int Minimum
    }
    LOT {
        date ExpiresOn "empty if it does not expire"
        int Units
    }
```

The first page answers two questions:

- **What is about to expire?** The lots that have expired or expire in the next seven days, the oldest first.
- **What has to be restocked?** The products with fewer units than their minimum. Expired units do not count.

When something is sold or thrown away, someone writes how many units of that lot are left. With none left, the lot is removed.

## Run it

You need the [.NET 11 SDK](https://dotnet.microsoft.com/download) and Docker. Commands are for PowerShell.

1. Clone the repository and start the site. The first time takes longer, because it downloads SQL Server and accepts the [license](https://go.microsoft.com/fwlink/?linkid=857698) of its free Developer edition.

   ```powershell
   git clone https://github.com/dragunDaniel/shop-stock
   ./shop-stock/scripts/start.ps1
   ```

2. Open <http://localhost:5400>. The password is random. It is `SHOP_PASSWORD`, in `shop-stock/.env`.

To use another password, change it in that file and start the site again. It needs an uppercase letter, a lowercase letter, a number and a symbol. Phones that signed in with the old one have to sign in again within half an hour.

If Windows blocks the script, run it with `powershell -ExecutionPolicy Bypass -File`, followed by its path.

`Ctrl+C` stops the site. SQL Server keeps running until you stop it with `docker compose stop`, from the `shop-stock` folder.

## Design decisions

- **Sending a form twice changes nothing.** The database allows one product per name, and one lot per product and date. A double click, or two phones at the same time, adds it once.
- **A forgotten date is not taken as "does not expire".** Each lot needs a date or an explicit mark.
- **A second delivery with the same date is never ignored.** The site says that the lot is already there and that its units have to be changed.
- **The site asks how many units are left, not how many were sold.** The answer is the same if the request arrives twice, and it corrects earlier mistakes.
- **Names ignore case and accents.** "cafe" finds "Café", and the two cannot be added as different products.
- **Days change at midnight in Argentina**, whatever the time zone of the server. A lot can still be sold on its expiry day.
- **The pages have no JavaScript.** Blazor renders them on the server.
- **Five wrong passwords lock the sign-in for five minutes.** Phones that are already signed in keep working.

## Where to look in the code

| File | What it does |
|---|---|
| [StockService.cs](src/ShopStock/StockService.cs) | What expires, what to restock and every change of units. Start here |
| [ShopDbContext.cs](src/ShopStock/ShopDbContext.cs) | The tables, and the rules that prevent duplicates |
| [Today.razor](src/ShopStock/Components/Pages/Today.razor) | The page of the day |
| [ProductDetails.razor](src/ShopStock/Components/Pages/ProductDetails.razor) | A product, its lots and the form to add another |
| [StockServiceTests.cs](tests/ShopStock.Tests/StockServiceTests.cs) | Expiry dates, minimums and repeated forms, tested |

## Tests

```powershell
dotnet test
```

They need Docker running. They use the real site with a temporary SQL Server.

## Limits

- No shop has used it yet.
- It is set up to run on one computer. To open it from a phone it has to be published, with HTTPS.
- Everyone in the shop shares one password, and there is no record of who changed what.
- Products can be changed but not deleted.
