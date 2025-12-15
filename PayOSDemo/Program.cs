using Net.payOS;   
using Net.payOS.Types;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddControllersWithViews();

builder.Services.AddSingleton(provider =>
{
    var cfg = provider.GetRequiredService<IConfiguration>().GetSection("PayOS");
    return new PayOS(
        cfg["ClientId"],
        cfg["ApiKey"],
        cfg["ChecksumKey"]
    );
});
builder.Services.AddSingleton<PayOSDemo.Services.DonationService>();


var app = builder.Build();

// Configure the HTTP request pipeline.
if (!app.Environment.IsDevelopment())
{
    app.UseExceptionHandler("/Home/Error");
    // The default HSTS value is 30 days. You may want to change this for production scenarios, see https://aka.ms/aspnetcore-hsts.
    app.UseHsts();
}

app.UseHttpsRedirection();

// Phải đặt UseDefaultFiles TRƯỚC UseStaticFiles
app.UseDefaultFiles();
app.UseStaticFiles();

app.UseRouting();

app.UseAuthorization();

// Map API routes trước
app.MapControllers();

// Fallback: nếu không match route nào thì về index.html
app.MapFallbackToFile("index.html");

app.Run();
