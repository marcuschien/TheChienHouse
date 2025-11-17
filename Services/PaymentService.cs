// Services/PaymentService.cs
using Microsoft.EntityFrameworkCore;
using TheChienHouse.Models;
using Stripe;

namespace TheChienHouse.Services
{
    public class PaymentService : IPaymentService
    {
        private readonly RetailContext _context;
        private readonly ILogger<PaymentService> _logger;

        public PaymentService(RetailContext context, ILogger<PaymentService> logger)
        {
            _context = context;
            _logger = logger;
        }

        public async Task<PaymentIntent> CreatePaymentIntentAsync(Sale sale)
        {
            var options = new PaymentIntentCreateOptions
            {
                Amount = (long)(sale.Total * 100), // Convert to cents
                Currency = "usd",
                AutomaticPaymentMethods = new PaymentIntentAutomaticPaymentMethodsOptions
                {
                    Enabled = true,
                },
                Metadata = new Dictionary<string, string>
                {
                    { "sale_id", sale.Id.ToString() },
                    { "order_date", sale.CreatedAt.ToString("O") }
                }
            };

            var service = new PaymentIntentService();
            var paymentIntent = await service.CreateAsync(options);

            // Update sale with payment intent ID
            sale.StripePaymentIntentId = paymentIntent.Id;
            sale.PaymentStatus = PaymentStatus.Processing;
            sale.UpdatedAt = DateTime.UtcNow;

            await _context.SaveChangesAsync();
            _logger.LogInformation("Created PaymentIntent {PaymentIntentId} for Sale {SaleId}",
                paymentIntent.Id, sale.Id);

            return paymentIntent;
        }

        public async Task<Sale> UpdateSalePaymentStatusAsync(Guid saleId, string paymentIntentId, PaymentStatus status)
        {
            var sale = await _context.Sales
                .Include(s => s.LineItems)
                .FirstOrDefaultAsync(s => s.Id == saleId);

            if (sale == null)
            {
                _logger.LogError("Sale {SaleId} not found for payment update", saleId);
                throw new KeyNotFoundException($"Sale with ID {saleId} not found.");
            }

            sale.PaymentStatus = status;
            sale.StripePaymentIntentId = paymentIntentId;
            sale.UpdatedAt = DateTime.UtcNow;

            if (status == PaymentStatus.Succeeded)
            {
                sale.PaidAt = DateTime.UtcNow;
            }

            await _context.SaveChangesAsync();
            _logger.LogInformation("Updated Sale {SaleId} payment status to {Status}", saleId, status);

            return sale;
        }

        public async Task<PaymentIntent> GetPaymentIntentAsync(string paymentIntentId)
        {
            var service = new PaymentIntentService();
            return await service.GetAsync(paymentIntentId);
        }
    }
}