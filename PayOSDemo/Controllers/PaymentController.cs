using Microsoft.AspNetCore.Mvc;
using Net.payOS;
using Net.payOS.Types;
using PayOSDemo.Services;

namespace PayOSDemo.Controllers
{
    public class PaymentController : Controller
    {
        private readonly PayOS _payOS;
        private readonly DonationService _donationService;

        public PaymentController(PayOS payOS, DonationService donationService)
        {
            _payOS = payOS;
            _donationService = donationService;
        }

        // API: Lấy danh sách donations thành công
        [HttpGet]
        [Route("api/donations")]
        public IActionResult GetDonations()
        {
            var donations = _donationService.GetSuccessful()
                .Select(d => new
                {
                    avatar = GetRandomEmoji(),
                    name = $"Ẩn danh #{d.OrderCode % 1000}",
                    message = GetMessageByAmount(d.Amount),
                    amount = d.Amount,
                    time = (d.PaidAt ?? d.CreatedAt).ToString("o") // ISO 8601 format với timezone
                });
            return Json(donations);
        }

        // API: Tạo payment link cho trang "Nuôi Tôi"
        [HttpPost]
        [Route("api/payment/donate")]
        public async Task<IActionResult> CreateDonateLink([FromBody] DonateRequest request)
        {
            try
            {
                long orderCode = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds();

                var items = new List<ItemData>
                {
                    new(request.Description ?? "Donate - Nuôi Tôi", 1, request.Amount)
                };

                var baseUrl = $"{Request.Scheme}://{Request.Host}";
                string returnUrl = $"{baseUrl}/payment/return?orderCode={orderCode}";
                string cancelUrl = $"{baseUrl}/payment/cancel?orderCode={orderCode}";

                var paymentData = new PaymentData(
                    orderCode: orderCode,
                    amount: request.Amount,
                    description: $"Donate #{orderCode}",
                    items: items,
                    cancelUrl: cancelUrl,
                    returnUrl: returnUrl
                );

                Console.WriteLine($"[DEBUG] Creating payment: OrderCode={orderCode}, Amount={request.Amount}");
                var result = await _payOS.createPaymentLink(paymentData);
                Console.WriteLine($"[DEBUG] Payment created successfully: {result.checkoutUrl}");

                // Lưu vào JSON file
                _donationService.Add(new Donation
                {
                    OrderCode = orderCode,
                    Amount = request.Amount,
                    Description = request.Description,
                    Status = "PENDING"
                });

                return Json(new { success = true, checkoutUrl = result.checkoutUrl, orderCode });
            }
            catch (Exception ex)
            {
                Console.WriteLine($"[ERROR] Payment creation failed: {ex.Message}");
                Console.WriteLine($"[ERROR] Stack trace: {ex.StackTrace}");
                return Json(new { success = false, error = ex.Message });
            }
        }

        [HttpGet]
        [Route("payment/return")]
        public async Task<IActionResult> Return(long orderCode, string? status = null)
        {
            var donation = _donationService.GetByOrderCode(orderCode);
            var localStatus = donation?.Status ?? "UNKNOWN";

            if (string.Equals(status, "PAID", StringComparison.OrdinalIgnoreCase))
            {
                _donationService.UpdateStatus(orderCode, "SUCCESS");
                localStatus = "SUCCESS";
            }

            if (localStatus != "SUCCESS")
            {
                for (int i = 0; i < 2; i++)
                {
                    try
                    {
                        var info = await _payOS.getPaymentLinkInformation(orderCode);
                        if (string.Equals(info.status, "PAID", StringComparison.OrdinalIgnoreCase))
                        {
                            _donationService.UpdateStatus(orderCode, "SUCCESS");
                            localStatus = "SUCCESS";
                            break;
                        }
                    }
                    catch { }
                    await Task.Delay(300);
                }
            }

            // Redirect về trang chủ với thông báo
            if (localStatus == "SUCCESS")
                return Redirect("/?success=true");
            return Redirect("/?success=false");
        }

        [HttpGet]
        [Route("payment/cancel")]
        public IActionResult Cancel(long orderCode)
        {
            _donationService.UpdateStatus(orderCode, "CANCELLED");
            return Redirect("/?cancelled=true");
        }

        // Webhook từ PayOS
        [HttpPost]
        [Route("api/webhook")]
        public IActionResult Webhook([FromBody] WebhookData data)
        {
            try
            {
                if (data?.data != null && data.data.orderCode > 0)
                {
                    if (string.Equals(data.code, "00") || string.Equals(data.data.code, "00"))
                    {
                        _donationService.UpdateStatus(data.data.orderCode, "SUCCESS");
                    }
                }
                return Ok(new { success = true });
            }
            catch
            {
                return Ok(new { success = true }); // Luôn trả 200 để PayOS không retry
            }
        }

        public class WebhookData
        {
            public string? code { get; set; }
            public WebhookPaymentData? data { get; set; }
        }

        public class WebhookPaymentData
        {
            public long orderCode { get; set; }
            public string? code { get; set; }
        }

        public class DonateRequest
        {
            public int Amount { get; set; }
            public string? Description { get; set; }
        }

        private static string GetRandomEmoji()
        {
            var emojis = new[] { "😇", "🥰", "😎", "🤩", "💖", "🌟", "✨", "🎉", "💪", "🙏" };
            return emojis[new Random().Next(emojis.Length)];
        }

        private static string GetMessageByAmount(int amount) => amount switch
        {
            <= 20000 => "Ủng hộ dev ly trà đá! 🍵",
            <= 50000 => "Mời dev tô phở nóng! 🍜",
            <= 100000 => "Cà phê cho dev thức đêm! ☕",
            <= 200000 => "Pizza party cho dev! 🍕",
            <= 500000 => "Game mới cho dev giải trí! 🎮",
            _ => "VIP Supporter! Cảm ơn nhiều! 💎"
        };
    }
}
