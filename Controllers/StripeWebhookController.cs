// Controllers/StripeWebhookController.cs
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Options;
using Stripe;
using TheChienHouse.Models;
using TheChienHouse.Services;

namespace TheChienHouse.Controllers
{
    [Route("api/[controller]")]
    [ApiController]
    public class StripeWebhookController : ControllerBase
    {
        private readonly IPaymentService _paymentService;
        private readonly ILogger<StripeWebhookController> _logger;
        private readonly string _webhookSecret;

        public StripeWebhookController(
            IPaymentService paymentService,
            ILogger<StripeWebhookController> logger,
            IOptions<StripeSettings> stripeSettings)
        {
            _paymentService = paymentService;
            _logger = logger;
            _webhookSecret = stripeSettings.Value.WebhookSecret;
        }

        [HttpPost]
        public async Task<IActionResult> HandleWebhook()
        {
            var json = await new StreamReader(HttpContext.Request.Body).ReadToEndAsync();

            try
            {
                Event stripeEvent = EventUtility.ConstructEvent(
                    json,
                    Request.Headers["Stripe-Signature"],
                    _webhookSecret,
                    throwOnApiVersionMismatch: false
                );

                _logger.LogInformation("Received Stripe webhook event: {EventType}", stripeEvent.Type);

                // Handle the event
                if (stripeEvent.Type == EventTypes.PaymentIntentSucceeded)
                {
                    var paymentIntent = stripeEvent.Data.Object as PaymentIntent;
                    await HandlePaymentSucceeded(paymentIntent!);
                }
                else if (stripeEvent.Type == EventTypes.PaymentIntentPaymentFailed)
                {
                    var paymentIntent = stripeEvent.Data.Object as PaymentIntent;
                    await HandlePaymentFailed(paymentIntent!);
                }
                else if (stripeEvent.Type == EventTypes.PaymentIntentCanceled)
                {
                    var paymentIntent = stripeEvent.Data.Object as PaymentIntent;
                    await HandlePaymentCanceled(paymentIntent!);
                }
                else
                {
                    _logger.LogInformation("Unhandled event type: {EventType}", stripeEvent.Type);
                }

                return Ok();
            }
            catch (StripeException e)
            {
                _logger.LogError(e, "Stripe webhook error");
                return BadRequest();
            }
            catch (Exception e)
            {
                _logger.LogError(e, "Error processing webhook");
                return StatusCode(500);
            }
        }

        private async Task HandlePaymentSucceeded(PaymentIntent paymentIntent)
        {
            var saleId = Guid.Parse(paymentIntent.Metadata["sale_id"]);

            await _paymentService.UpdateSalePaymentStatusAsync(
                saleId,
                paymentIntent.Id,
                PaymentStatus.Succeeded
            );

            _logger.LogInformation(
                "Payment succeeded for Sale {SaleId}, PaymentIntent {PaymentIntentId}",
                saleId,
                paymentIntent.Id
            );

            // TODO: Send confirmation email to customer
            // TODO: Update inventory if needed
        }

        private async Task HandlePaymentFailed(PaymentIntent paymentIntent)
        {
            var saleId = Guid.Parse(paymentIntent.Metadata["sale_id"]);

            await _paymentService.UpdateSalePaymentStatusAsync(
                saleId,
                paymentIntent.Id,
                PaymentStatus.Failed
            );

            _logger.LogWarning(
                "Payment failed for Sale {SaleId}, Reason: {FailureMessage}",
                saleId,
                paymentIntent.LastPaymentError?.Message ?? "Unknown"
            );

            // TODO: Send payment failed email to customer
        }

        private async Task HandlePaymentCanceled(PaymentIntent paymentIntent)
        {
            var saleId = Guid.Parse(paymentIntent.Metadata["sale_id"]);

            await _paymentService.UpdateSalePaymentStatusAsync(
                saleId,
                paymentIntent.Id,
                PaymentStatus.Cancelled
            );

            _logger.LogInformation("Payment canceled for Sale {SaleId}", saleId);
        }
    }
}