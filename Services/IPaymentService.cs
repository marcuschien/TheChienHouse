using Stripe;
using TheChienHouse.Models;

namespace TheChienHouse.Services
{
    public interface IPaymentService
    {
        Task<PaymentIntent> CreatePaymentIntentAsync(Sale sale);
        Task<Sale> UpdateSalePaymentStatusAsync(Guid saleId, string paymentIntentId, PaymentStatus status);
        Task<PaymentIntent> GetPaymentIntentAsync(string paymentIntentId);
    }
}
