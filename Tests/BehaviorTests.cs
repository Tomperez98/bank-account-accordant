namespace BankAccountAccordant.Tests;

using Microsoft.Accordant;
using NUnit.Framework;

// Model-only validation: every assertion runs against the spec (the model),
// no implementation / system-under-test involved. `spec.Allows(...)` is the
// oracle; `VisualizeStateSpace` explores the reachable state graph.
public class BehaviorTests
{
    static Spec<BankState> Spec() => BankSpec.Create();

    static BankState StateOf(StateProfile profile) => (BankState)profile.SingleState();

    [Test]
    public void CreateAccount_PersistsAccount()
    {
        var spec = Spec();
        var create = spec.GetOperation<CreateAccountRequest, CreateAccountResponse>(
            "Create Account"
        );

        var (ok, why, next) = spec.Allows(
            create,
            new CreateAccountRequest("a"),
            new CreateAccountResponse.Created(0),
            new BankState()
        );

        Assert.That(ok, Is.True, why);
        // Regression guard: the old ThenState used Array.Append (a no-op),
        // so the account never reached the state.
        Assert.That(StateOf(next).Account.Any(a => a.Id == "a"), Is.True);
    }

    [Test]
    public void CreateAccount_RejectsBlankId()
    {
        var spec = Spec();
        var create = spec.GetOperation<CreateAccountRequest, CreateAccountResponse>(
            "Create Account"
        );

        var (ok, _, _) = spec.Allows(
            create,
            new CreateAccountRequest("  "),
            new CreateAccountResponse.BadRequest("blank"),
            new BankState()
        );

        Assert.That(ok, Is.True);
    }

    [Test]
    public void Deposit_AfterCreateUpdatesBalance()
    {
        var spec = Spec();
        var create = spec.GetOperation<CreateAccountRequest, CreateAccountResponse>(
            "Create Account"
        );
        var deposit = spec.GetOperation<DepositRequest, DepositResponse>("Deposit");

        var afterCreate = StateOf(
            spec.Allows(
                    create,
                    new CreateAccountRequest("a"),
                    new CreateAccountResponse.Created(0),
                    new BankState()
                )
                .Item3
        );

        var (ok, why, next) = spec.Allows(
            deposit,
            new DepositRequest("a", 100),
            new DepositResponse.Ok(100),
            afterCreate
        );

        Assert.That(ok, Is.True, why);
        Assert.That(StateOf(next).Account.Single(a => a.Id == "a").Balance, Is.EqualTo(100m));
    }

    [Test]
    public void Deposit_RejectsNonPositiveAmmount()
    {
        var spec = Spec();
        var deposit = spec.GetOperation<DepositRequest, DepositResponse>("Deposit");

        // A negative deposit must NOT be accepted as an Ok that shrinks the balance.
        var (okAsSuccess, _, _) = spec.Allows(
            deposit,
            new DepositRequest("a", -100),
            new DepositResponse.Ok(-100),
            new BankState { Account = [new Account { Id = "a", Balance = 0 }] }
        );
        Assert.That(okAsSuccess, Is.False);

        var (okAsBadRequest, why, _) = spec.Allows(
            deposit,
            new DepositRequest("a", -100),
            new DepositResponse.BadRequest("non-positive"),
            new BankState { Account = [new Account { Id = "a", Balance = 0 }] }
        );
        Assert.That(okAsBadRequest, Is.True, why);
    }

    [Test]
    public void Withdraw_RejectsNonPositiveAmmount()
    {
        var spec = Spec();
        var withdraw = spec.GetOperation<WithdrawRequest, WithdrawResponse>("Withdraw");

        var (okAsSuccess, _, _) = spec.Allows(
            withdraw,
            new WithdrawRequest("a", -100),
            new WithdrawResponse.Ok(100),
            new BankState { Account = [new Account { Id = "a", Balance = 0 }] }
        );
        Assert.That(okAsSuccess, Is.False);
    }

    // State-space exploration: walks the model end to end and proves that
    // non-zero balances are reachable, which only holds if Create persists
    // the account and Deposit/Withdraw thread the state correctly.
    [Test]
    public void StateSpace_ReachedNonZeroBalances()
    {
        var spec = Spec();
        var create = spec.GetOperation<CreateAccountRequest, CreateAccountResponse>(
            "Create Account"
        );
        var deposit = spec.GetOperation<DepositRequest, DepositResponse>("Deposit");
        var withdraw = spec.GetOperation<WithdrawRequest, WithdrawResponse>("Withdraw");
        var balance = spec.GetOperation<GetBalanceRequest, GetBalanceResponse>("Get Balance");

        var inputs = new InputSet();
        inputs.Add(create.With(new CreateAccountRequest("a"), "create-a"));
        inputs.Add(deposit.With(new DepositRequest("a", 100), "deposit-a"));
        inputs.Add(withdraw.With(new WithdrawRequest("a", 40), "withdraw-a"));
        inputs.Add(balance.With(new GetBalanceRequest("a"), "balance-a"));

        var dot = spec.VisualizeStateSpace(
            new BankState(),
            inputs,
            new TestGenerationOptions { MaxDepth = 5 },
            new VisualizationOptions()
        );

        Assert.That(dot, Does.Contain("100"), "deposit should be reachable");
        Assert.That(dot, Does.Contain("60"), "withdraw after deposit should be reachable");

        View(dot);
    }

    // Set ACCORDANT_VIEW=1 to see the graph. Streams DOT -> graphviz -> Preview
    // over pipes; nothing is written to the project.
    static void View(string dot)
    {
        if (Environment.GetEnvironmentVariable("ACCORDANT_VIEW") is null)
            return;

        var p = System.Diagnostics.Process.Start(
            new System.Diagnostics.ProcessStartInfo("bash", "-c \"dot -Tpng | open -f -a Preview\"")
            {
                RedirectStandardInput = true,
            }
        )!;
        p.StandardInput.Write(dot);
        p.StandardInput.Close();
        p.WaitForExit();
    }

    // Fuzz the model with seeded pseudo-random operation sequences. Every walk
    // is validated against the spec's expected outcomes and invariants, so a
    // violation (e.g. a negative balance) throws here. Drop the seed for a
    // fresh random run each time; keep it for reproducible failures.
    [Test]
    public void RandomWalks_RespectTheModel()
    {
        var spec = Spec();
        var create = spec.GetOperation<CreateAccountRequest, CreateAccountResponse>(
            "Create Account"
        );
        var deposit = spec.GetOperation<DepositRequest, DepositResponse>("Deposit");
        var withdraw = spec.GetOperation<WithdrawRequest, WithdrawResponse>("Withdraw");
        var balance = spec.GetOperation<GetBalanceRequest, GetBalanceResponse>("Get Balance");

        // Random walk randomizes operation ORDER; random amounts randomize the
        // VALUES. Seed the RNG so a failing walk is reproducible.
        var seed = 1234;
        var rng = new Random(seed);
        var inputs = new InputSet();
        inputs.Add(create.With(new CreateAccountRequest("a"), "create-a"));
        inputs.Add(balance.With(new GetBalanceRequest("a"), "balance-a"));
        for (var i = 0; i < 10; i++)
        {
            // negatives probe BadRequest, large ones probe InsufficientFunds
            var amount = (decimal)rng.Next(-50, 500);
            inputs.Add(deposit.With(new DepositRequest("a", amount), $"deposit-{i}"));
            inputs.Add(withdraw.With(new WithdrawRequest("a", amount), $"withdraw-{i}"));
        }

        var options = new TestGenerationOptions
        {
            MaxDepth = 8,
            SequentialTestCaseAlgorithm = SequentialTestCaseAlgorithms.CreateRandomWalk(
                numberOfWalks: 200,
                maxWalkLength: 8,
                seed
            ),
        };

        var cases = spec.GenerateTests(new BankState(), inputs, options);

        Assert.That(cases, Is.Not.Empty);
    }
}
