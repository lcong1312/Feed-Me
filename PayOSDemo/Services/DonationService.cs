using System.Text.Json;

namespace PayOSDemo.Services
{
    public class Donation
    {
        public long OrderCode { get; set; }
        public int Amount { get; set; }
        public string? Description { get; set; }
        public string Status { get; set; } = "PENDING";
        public DateTime CreatedAt { get; set; } = DateTime.Now;
        public DateTime? PaidAt { get; set; }
    }

    public class DonationService
    {
        private readonly string _filePath;
        private readonly object _lock = new();

        public DonationService(IWebHostEnvironment env)
        {
            // Dùng App_Data - IIS tự động có quyền ghi
            var dataFolder = Path.Combine(env.ContentRootPath, "App_Data");
            if (!Directory.Exists(dataFolder))
            {
                try 
                { 
                    Directory.CreateDirectory(dataFolder); 
                }
                catch 
                { 
                    // Fallback: dùng temp folder nếu không tạo được
                    dataFolder = Path.GetTempPath();
                }
            }
            _filePath = Path.Combine(dataFolder, "donations.json");
        }

        public List<Donation> GetAll()
        {
            lock (_lock)
            {
                if (!File.Exists(_filePath)) return new List<Donation>();
                var json = File.ReadAllText(_filePath);
                return JsonSerializer.Deserialize<List<Donation>>(json) ?? new List<Donation>();
            }
        }

        public List<Donation> GetSuccessful()
        {
            return GetAll()
                .Where(d => d.Status == "SUCCESS")
                .OrderByDescending(d => d.PaidAt ?? d.CreatedAt)
                .ToList();
        }

        public Donation? GetByOrderCode(long orderCode)
        {
            return GetAll().FirstOrDefault(d => d.OrderCode == orderCode);
        }

        public void Add(Donation donation)
        {
            lock (_lock)
            {
                var list = GetAll();
                list.Add(donation);
                Save(list);
            }
        }

        public void UpdateStatus(long orderCode, string status)
        {
            lock (_lock)
            {
                var list = GetAll();
                var donation = list.FirstOrDefault(d => d.OrderCode == orderCode);
                if (donation != null)
                {
                    donation.Status = status;
                    if (status == "SUCCESS") donation.PaidAt = DateTime.Now;
                    Save(list);
                }
            }
        }

        private void Save(List<Donation> list)
        {
            var json = JsonSerializer.Serialize(list, new JsonSerializerOptions { WriteIndented = true });
            File.WriteAllText(_filePath, json);
        }
    }
}
