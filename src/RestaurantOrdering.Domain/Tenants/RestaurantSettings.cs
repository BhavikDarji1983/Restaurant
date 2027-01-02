using RestaurantOrdering.Domain.Common;

namespace RestaurantOrdering.Domain.Tenants;

public sealed class RestaurantSettings : BaseEntity
{
    public Guid TenantId { get; private set; }
    public Guid RestaurantId { get; private set; }
    public string CurrencyCode { get; private set; } = "INR";
    public decimal TaxRatePercent { get; private set; }
    public decimal ServiceChargePercent { get; private set; }
    public bool AllowGuestCancellationBeforeConfirm { get; private set; } = true;
    public int QrSessionExpiryMinutes { get; private set; } = 180;
    public QrDisplayMode QrDisplayMode { get; private set; } = QrDisplayMode.DigitalMenu;

    private RestaurantSettings()
    {
    }

    public RestaurantSettings(
        Guid tenantId,
        Guid restaurantId,
        string currencyCode = "INR",
        decimal taxRatePercent = 5.00m,
        decimal serviceChargePercent = 0.00m,
        bool allowGuestCancellationBeforeConfirm = true,
        int qrSessionExpiryMinutes = 180)
    {
        if (tenantId == Guid.Empty || restaurantId == Guid.Empty)
        {
            throw new DomainException("invalid_settings_scope", "TenantId and RestaurantId are required.");
        }

        TenantId = tenantId;
        RestaurantId = restaurantId;
        Update(
            currencyCode,
            taxRatePercent,
            serviceChargePercent,
            allowGuestCancellationBeforeConfirm,
            qrSessionExpiryMinutes);
    }

    public void Update(
        string currencyCode,
        decimal taxRatePercent,
        decimal serviceChargePercent,
        bool allowGuestCancellationBeforeConfirm,
        int qrSessionExpiryMinutes)
    {
        if (string.IsNullOrWhiteSpace(currencyCode) || currencyCode.Trim().Length != 3)
        {
            throw new DomainException("invalid_currency_code", "Currency code must be a 3-letter ISO code.");
        }

        if (taxRatePercent < 0m || taxRatePercent > 100m)
        {
            throw new DomainException("invalid_tax_rate", "Tax rate percent must be between 0 and 100.");
        }

        if (serviceChargePercent < 0m || serviceChargePercent > 100m)
        {
            throw new DomainException("invalid_service_charge", "Service charge percent must be between 0 and 100.");
        }

        if (qrSessionExpiryMinutes < 15 || qrSessionExpiryMinutes > 1440)
        {
            throw new DomainException(
                "invalid_session_expiry",
                "QR session expiry must be between 15 and 1440 minutes.");
        }

        CurrencyCode = currencyCode.Trim().ToUpperInvariant();
        TaxRatePercent = decimal.Round(taxRatePercent, 2, MidpointRounding.AwayFromZero);
        ServiceChargePercent = decimal.Round(serviceChargePercent, 2, MidpointRounding.AwayFromZero);
        AllowGuestCancellationBeforeConfirm = allowGuestCancellationBeforeConfirm;
        QrSessionExpiryMinutes = qrSessionExpiryMinutes;
    }

    public void SetQrDisplayMode(QrDisplayMode mode)
    {
        if (!Enum.IsDefined(mode))
        {
            throw new DomainException("invalid_qr_display_mode", "QR display mode must be DigitalMenu or Brochure.");
        }

        QrDisplayMode = mode;
    }
}
