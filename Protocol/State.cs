namespace BankAccountAccordant;

[Microsoft.Accordant.State]
public partial class Account
{
    public string Id { get; set; } = null!;
    public decimal Balance { get; set; }
}

[Microsoft.Accordant.State]
public partial class BankState
{
    public Account[] Account { get; set; } = [];
};
