namespace BankAccountAccordant;

using Microsoft.Accordant;

public sealed class BankSpec
{
    public static Spec<BankState> Create()
    {
        var spec = Spec.For<BankState>();

        spec.Operation<CreateAccountRequest, CreateAccountResponse>(
            "Create Account",
            (request, state) =>
            {
                if (string.IsNullOrWhiteSpace(request.AccountId))
                    return Expect
                        .That<CreateAccountResponse>(
                            r => r is CreateAccountResponse.BadRequest,
                            "bad request"
                        )
                        .SameState();

                var existing = state.Account.FirstOrDefault(a => a.Id == request.AccountId);
                if (existing is not null)
                    return Expect
                        .That<CreateAccountResponse>(
                            r => r is CreateAccountResponse.AlreadyExists,
                            "already exists"
                        )
                        .SameState();

                return Expect
                    .That<CreateAccountResponse>(
                        r => r is CreateAccountResponse.Created c && c.Balance == 0,
                        "created"
                    )
                    .ThenState<BankState>(s =>
                        s.Account = [.. s.Account, new Account { Id = request.AccountId, Balance = 0 }]
                    );
            }
        );

        spec.Operation<GetBalanceRequest, GetBalanceResponse>(
            "Get Balance",
            (request, state) =>
            {
                var account = state.Account.FirstOrDefault(a => a.Id == request.AccountId);
                if (account is null)
                    return Expect
                        .That<GetBalanceResponse>(
                            r => r is GetBalanceResponse.NotFound,
                            "not found"
                        )
                        .SameState();

                return Expect
                    .That<GetBalanceResponse>(
                        r => r is GetBalanceResponse.Ok o && o.Balance == account.Balance,
                        "found"
                    )
                    .SameState();
            }
        );

        spec.Operation<DepositRequest, DepositResponse>(
            "Deposit",
            (request, state) =>
            {
                if (request.Amount <= 0)
                    return Expect
                        .That<DepositResponse>(r => r is DepositResponse.BadRequest, "bad request")
                        .SameState();

                var account = state.Account.FirstOrDefault(a => a.Id == request.AccountId);
                if (account is null)
                    return Expect
                        .That<DepositResponse>(r => r is DepositResponse.NotFound, "not found")
                        .SameState();

                var newBalance = account.Balance + request.Amount;
                return Expect
                    .That<DepositResponse>(
                        r => r is DepositResponse.Ok o && o.Balance == newBalance,
                        "deposited"
                    )
                    .ThenState<BankState>(s =>
                    {
                        s.Account.First(a => a.Id == request.AccountId).Balance = newBalance;
                        Invariant.Assert(s.Account.All(a => a.Balance >= 0), "balance must be non-negative");
                    });
            }
        );

        spec.Operation<WithdrawRequest, WithdrawResponse>(
            "Withdraw",
            (request, state) =>
            {
                if (request.Amount <= 0)
                    return Expect
                        .That<WithdrawResponse>(r => r is WithdrawResponse.BadRequest, "bad request")
                        .SameState();

                var account = state.Account.FirstOrDefault(a => a.Id == request.AccountId);
                if (account is null)
                    return Expect
                        .That<WithdrawResponse>(r => r is WithdrawResponse.NotFound, "not found")
                        .SameState();

                if (account.Balance < request.Amount)
                    return Expect
                        .That<WithdrawResponse>(
                            r => r is WithdrawResponse.InsufficientFunds,
                            "insufficient funds"
                        )
                        .SameState();

                var newBalance = account.Balance - request.Amount;
                return Expect
                    .That<WithdrawResponse>(
                        r => r is WithdrawResponse.Ok o && o.Balance == newBalance,
                        "withdrawn"
                    )
                    .ThenState<BankState>(s =>
                    {
                        s.Account.First(a => a.Id == request.AccountId).Balance = newBalance;
                        Invariant.Assert(s.Account.All(a => a.Balance >= 0), "balance must be non-negative");
                    });
            }
        );

        return spec;
    }
}
