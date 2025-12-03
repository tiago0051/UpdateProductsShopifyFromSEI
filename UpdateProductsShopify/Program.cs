

using System.Text;
using System.Text.Json;
using MySqlConnector;
using ShopifySharp;
using ShopifySharp.Filters;
using ShopifySharp.Lists;
using UpdateProductsShopify.Models;

string shopifyUrl = "https://pu1xbh-s2.myshopify.com";
string shopifySecret = "shopifySecret";

ProductService productService = new ProductService(shopifyUrl, shopifySecret);
ProductVariantService variantService = new ProductVariantService(shopifyUrl, shopifySecret);
InventoryLevelService inventoryLevelService = new InventoryLevelService(shopifyUrl, shopifySecret);
InventoryItemService inventoryItemService = new InventoryItemService(shopifyUrl, shopifySecret);

MySqlConnection CreateDbConnection()
{
    string connectionString = "Server=localhost;User ID=root;Password=rootpass;Database=sysloja"; 
    MySqlConnection connection = new MySqlConnection(connectionString);
    
    connection.Open();

    return connection;
}

List<ProductToMigrate>? FindProducts()
{
    List<ProductToMigrate>? existingProductsToMigrate = null;
    
    bool existsJson = File.Exists("products.json");
    if (existsJson)
    {
        string existingJson = File.ReadAllText("products.json").Replace("\n", "");
        
        var options = new JsonSerializerOptions { PropertyNameCaseInsensitive = true, IncludeFields = true};
        existingProductsToMigrate = JsonSerializer.Deserialize<List<ProductToMigrate>>(existingJson, options);
    }

    return existingProductsToMigrate;
}

void SaveProducts(List<ProductToMigrate> productsToMigrate)
{
    string json = JsonSerializer.Serialize(productsToMigrate);
    File.WriteAllText("products.json", json, Encoding.UTF8);
}

async Task UpdateLocalProductsFromShopify()
{
    List<ProductToMigrate>? existingProductsToMigrate = FindProducts();
    
    ProductListFilter listFilter = new ProductListFilter();
    listFilter.Status = "Active";
    
    ListResult<Product> listResult = await productService.ListAsync(listFilter);

    List<ProductToMigrate> productsToMigrate = new List<ProductToMigrate>();
    foreach (var shopifyProduct in listResult.Items)
    {
        foreach (var variant in shopifyProduct.Variants)
        {
            InventoryItem? item = null;
            if (variant.InventoryItemId.HasValue)
            {
                item = await inventoryItemService.GetAsync(variant.InventoryItemId.Value);
            }
            
            ProductToMigrate? product = null;
            if (existingProductsToMigrate != null)
            {
                product = existingProductsToMigrate.Find((p) => p.VariantId == variant.Id && p.ProductId == shopifyProduct.Id);

                if (product != null)
                {
                    product.ProductTitle = shopifyProduct.Title;
                    product.VariantTitle = variant.Title;
                }
            }

            if (product == null)
            {
                product = new ProductToMigrate(shopifyProduct.Id, shopifyProduct.Title, variant.Id, variant.Title, null, variant.InventoryQuantity, variant.Price, item?.Cost);
            }
            
            productsToMigrate.Add(product);
            
            Console.WriteLine(product.ProductTitle);
            
            Thread.Sleep(100); 
        }
    }

    SaveProducts(productsToMigrate);
}

async Task UpdateLocalProductFromSei()
{
    MySqlConnection connection = CreateDbConnection();
    
    List<ProductToMigrate>? existingProductsToMigrate = FindProducts();

    if (existingProductsToMigrate == null) return;

    List<ProductToMigrate> productsToMigrate = new List<ProductToMigrate>();
    foreach (var productToMigrate in existingProductsToMigrate)
    {
        ProductToMigrate product = productToMigrate;
        if (product.ExternalId != null)
        {
            MySqlCommand cmd = connection.CreateCommand();
        
            cmd.CommandText = "SELECT p.EstAtu, p.PcoVen, p.PcoCus FROM produtos p WHERE p.CodPro = @id";
            cmd.Parameters.AddWithValue("id", productToMigrate.ExternalId);
        
            MySqlDataReader result = await cmd.ExecuteReaderAsync();

            while (result.Read())
            {
                product.StorageAmount = (long) result.GetDouble("EstAtu");
                product.Price = result.GetDecimal("PcoVen");
                product.CostPrice = result.GetDecimal("PcoCus");
            }
        
            await result.CloseAsync();   
            
        }
        
        productsToMigrate.Add(product);
    }
    
    SaveProducts(productsToMigrate);
}

async Task UpdateShopifyProductsFromLocal()
{
    List<ProductToMigrate>? existingProductsToMigrate = FindProducts();

    if (existingProductsToMigrate == null) return;

    foreach (var productToMigrate in existingProductsToMigrate)
    {
        if (productToMigrate.ExternalId != null && productToMigrate.ProductId != null &&
            productToMigrate.VariantId != null)
        {
            long variantId = (long) productToMigrate.VariantId;
            
            ProductVariant variant = await variantService.GetAsync(variantId);
            Thread.Sleep(500);

            if (variant.InventoryItemId != null)
            {
                var filter = new InventoryLevelListFilter()
                {
                    InventoryItemIds = new List<long>()
                    {
                        variant.InventoryItemId.Value,
                    }
                };

                var levels = await inventoryLevelService.ListAsync(filter);
                Thread.Sleep(500);
                var level = levels.Items.Single();
                    
                level.Available = productToMigrate.StorageAmount;

                await inventoryLevelService.SetAsync(level);
                Thread.Sleep(500);

                var item = await inventoryItemService.GetAsync(variant.InventoryItemId.Value);
                Thread.Sleep(500);
                
                item.Cost = productToMigrate.CostPrice;
                await inventoryItemService.UpdateAsync(variant.InventoryItemId.Value, item);
                Thread.Sleep(500);
            }
            
            variant.Price = productToMigrate.Price;

            await variantService.UpdateAsync(variantId, variant);
            Thread.Sleep(500);
            Console.WriteLine(productToMigrate.ProductTitle);
        }
    }
}

async Task Main()
{
    await UpdateLocalProductsFromShopify();
    await UpdateLocalProductFromSei();
    await UpdateShopifyProductsFromLocal();
}

await Main();