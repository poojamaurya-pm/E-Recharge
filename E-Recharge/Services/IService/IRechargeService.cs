using E_Recharge.Models.DTOs;

namespace E_Recharge.Services.IService;

public interface IRechargeService
{
    Task<TopUpResponse> OnlineTopUpAsync(OnlineTopUpRequest request);
    Task<TopUpResponse> CashTopUpAsync(CashTopUpRequest request);
    Task<MeterReadingResponse> RecordMeterReadingAsync(MeterReadingRequest request);
}
