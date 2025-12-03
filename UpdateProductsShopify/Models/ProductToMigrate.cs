using System.Text.Json.Serialization;
using ShopifySharp;

namespace UpdateProductsShopify.Models;

public class ProductToMigrate
{
    public long? ProductId { get; set; }
    public string ProductTitle { get; set; }
    public long? VariantId { get; set; }
    public string VariantTitle { get; set; }
    public long? ExternalId { get; set; }
    public long? StorageAmount { get; set; }
    public decimal? Price { get; set; }
    public decimal? CostPrice { get; set; }

    [JsonConstructor]
    public ProductToMigrate(long? productId, string productTitle, long? variantId, string variantTitle, long? externalId, long? storageAmount, decimal? price, decimal? costPrice)
    {
        this.ProductId = productId;
        this.ProductTitle = productTitle;
        this.VariantId = variantId;
        this.VariantTitle = variantTitle;
        this.ExternalId = externalId;
        this.StorageAmount = storageAmount;
        this.Price = price;
        this.CostPrice = costPrice;
    }
}