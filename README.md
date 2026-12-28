# Shop stock

A website where a small shop sees what is about to expire and what it has to restock.
Built with C#, Blazor, Entity Framework Core and SQL Server on .NET 11.

It is made for the phone of the shop. The screens are in Spanish, because it is for shops in Argentina. The code is in English.

<p>
  <img src="docs/today.png" width="300" alt="Today's page: five lots that expired or are about to, and three products to restock">
  <img src="docs/product.png" width="300" alt="A product with four lots, each with its expiry date and the units left, and the form to add another">
</p>

## How it works

The shop adds its products, each with a minimum of units. Each product has lots: the units that expire on the same day.

The first page answers two questions:

- **What is about to expire?** The lots that have expired or expire in the next seven days, the oldest first.
- **What has to be restocked?** The products with fewer units than their minimum. Expired units do not count.

When something is sold or thrown away, someone writes how many units of that lot are left. With none left, the lot is removed.

## Run it

You need the [.NET 11 SDK](https://dotnet.microsoft.com/download) and Docker. Commands are for PowerShell.

1. Clone the repository and start the site. The first time takes longer, because it downloads SQL Server.

   ```powershell
   git clone https://github.com/dragunDaniel/shop-stock
   ./shop-stock/scripts/start.ps1
   ```

2. Open <http://localhost:5400>. The password is random. It is `SHOP_PASSWORD`, in `shop-stock/.env`.

To use another password, change it in that file and start the site again. It needs an uppercase letter, a lowercase letter, a number and a symbol. Phones that signed in with the old one have to sign in again within half an hour.

If Windows blocks the script, run it with `powershell -ExecutionPolicy Bypass -File`, followed by its path.

`Ctrl+C` stops the site. SQL Server keeps running until you stop it with `docker compose stop`, from the `shop-stock` folder.

## Tests

```powershell
dotnet test
```

They need Docker running. They use the real site with a temporary SQL Server.

## Design decisions

- **Sending a form twice changes nothing.** The database allows one product per name, and one lot per product and date. A double click, or two phones at the same time, adds it once.
- **A forgotten date is not taken as "does not expire".** Each lot needs a date or an explicit mark.
- **A second delivery with the same date is never ignored.** The site says that the lot is already there and that its units have to be changed.
- **The site asks how many units are left, not how many were sold.** The answer is the same if the request arrives twice, and it corrects earlier mistakes.
- **Names ignore case and accents.** "cafe" finds "Café", and the two cannot be added as different products.
- **Days change at midnight in Argentina**, whatever the time zone of the server. A lot can still be sold on its expiry day.
- **The pages have no JavaScript.** Blazor renders them on the server.
- **Five wrong passwords lock the sign-in for five minutes.** Phones that are already signed in keep working.

## Limits

- No shop has used it yet.
- It is set up to run on one computer. To open it from a phone it has to be published, with HTTPS.
- Everyone in the shop shares one password, and there is no record of who changed what.
- Products can be changed but not deleted.
