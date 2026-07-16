namespace BankAccountAccordant;

public record CreateAccountRequest(string AccountId);

public record GetBalanceRequest(string AccountId);

public record DepositRequest(string AccountId, decimal Amount);

public record WithdrawRequest(string AccountId, decimal Amount);
