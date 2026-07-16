namespace BankAccountAccordant;

public abstract record CreateAccountResponse
{
    private CreateAccountResponse() { }

    public sealed record Created(decimal Balance) : CreateAccountResponse;

    public sealed record AlreadyExists() : CreateAccountResponse;

    public sealed record BadRequest(string Message) : CreateAccountResponse;
}

public abstract record GetBalanceResponse
{
    private GetBalanceResponse() { }

    public sealed record Ok(decimal Balance) : GetBalanceResponse;

    public sealed record NotFound() : GetBalanceResponse;
}

public abstract record DepositResponse
{
    private DepositResponse() { }

    public sealed record Ok(decimal Balance) : DepositResponse;

    public sealed record NotFound() : DepositResponse;

    public sealed record BadRequest(string Message) : DepositResponse;
}

public abstract record WithdrawResponse
{
    private WithdrawResponse() { }

    public sealed record Ok(decimal Balance) : WithdrawResponse;

    public sealed record NotFound() : WithdrawResponse;

    public sealed record InsufficientFunds(decimal Balance, decimal Requested) : WithdrawResponse;

    public sealed record BadRequest(string Message) : WithdrawResponse;
}
