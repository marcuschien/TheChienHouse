
using Microsoft.AspNetCore.Mvc;
using Stripe;
using TheChienHouse.Models;
using TheChienHouse.Services;
using static LineItemDTO;
using static TheChienHouse.Models.SaleDTO;

namespace TheChienHouse.Controllers
{
    [Route("api/[controller]")]
    [ApiController]
    public class SalesController : ControllerBase
    {
        private readonly ISaleService _saleService;
        private readonly ILineItemService _lineItemService;
        private readonly ILogger<SalesController> _logger = LoggerFactory.Create(builder => builder.AddConsole()).CreateLogger<SalesController>(); //TODO: Move me

        public SalesController(ISaleService saleService, ILineItemService lineItemService)
        {
            _saleService = saleService;
            _lineItemService = lineItemService;
        }

        // POST: api/Sales
        // To protect from overposting attacks, see https://go.microsoft.com/fwlink/?linkid=2123754
        [HttpPost]
        public async Task<ActionResult<SaleCreateResponse>> PostSale(SaleRequest request)
        {
            _logger.LogInformation($"PostSale called with Request ID: {request.LineItems}"); //TODO: Add IDs to each request for debugging.
            if (!ModelState.IsValid)
            {
                return BadRequest(ModelState);
            }
            Dictionary<Guid, Tuple<int, decimal>> lineItemDict = new Dictionary<Guid, Tuple<int, decimal>>();
            foreach (var lineItem in request.LineItems)
            {
                lineItemDict.Add(lineItem.MenuItemForSale, new Tuple<int, decimal>(lineItem.Quantity, lineItem.Discount));
            }
            List<Models.LineItem> lineItems = await _lineItemService.CreateLineItemsAsync(lineItemDict);
            Sale sale = await _saleService.CreateSaleAsync(lineItems, request.SaleDiscount);
            var paymentIntentService = new PaymentIntentService();
            var paymentIntent = await paymentIntentService.CreateAsync(new PaymentIntentCreateOptions
            {
                Amount = (long)(sale.Total * 100), // Convert to cents
                Currency = "cad",
                Customer = sale.CustomerID?.ToString(),
                Description = $"Payment for Sale ID: {sale.Id}",
                //Should I create a UsersController to manage customers? That way I can grab emails/phone numbers easily. 
                //TODO: Add ReceiptEmail here
                Metadata = new Dictionary<string, string>
                {
                    { "sale_id", sale.Id.ToString() }
                }
                
            });
            return CreatedAtAction(nameof(PostSale), new
            {
                Sale = MapToResponse(sale, paymentIntent.ClientSecret),
                ClientSecret = paymentIntent.ClientSecret
            });
        }

        [HttpGet]
        public async Task<ActionResult<List<SaleResponse>>> GetSales()
        {
            List<Sale> sales = await _saleService.GetAllSalesAsync();
            List<SaleResponse> response = sales.Select(sale => MapToResponse(sale)).ToList();
            return Ok(response);
        }

        private SaleCreateResponse MapToResponse(Sale sale, string clientSecret)
        {
            return new SaleCreateResponse
            (
                sale.Id,
                sale.CustomerID,
                sale.LineItems,
                sale.Total,
                sale.Discount,
                clientSecret, // Frontend needs this to complete payment
                sale.StripePaymentIntentId ?? string.Empty,
                sale.PaymentStatus,
                sale.CreatedAt,
                sale.UpdatedAt
            );
        }

        private SaleResponse MapToResponse(Sale sale)
        {
            return new SaleResponse
            (
                sale.Id,
                sale.CustomerID,
                sale.LineItems,
                sale.Total,
                sale.Discount,
                sale.PaymentStatus,
                sale.CreatedAt,
                sale.UpdatedAt
            );
        }
    }
}
