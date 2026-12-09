using Mingle.API.Controllers;
using Mingle.Contracts;

namespace Mingle.API.Tests;

public class AccountRulesTests
{
    [Theory]
    [InlineData("Ani", true)]
    [InlineData("Արման_7", true)]
    [InlineData("Костя.k", true)]
    [InlineData("ab", false)] // too short
    [InlineData("has space", false)]
    [InlineData("semi;colon", false)]
    [InlineData("averyveryverylongname1234", false)] // 25 letters
    public void Usernames_are_letters_digits_and_a_few_marks(string name, bool ok) =>
        Assert.Equal(ok, AccountRules.IsUsername(name));

    [Theory]
    [InlineData("ani@example.com", true)]
    [InlineData("a.b@mail.am", true)]
    [InlineData("no-at.example.com", false)]
    [InlineData("two@@example.com", false)]
    [InlineData("ani@localhost", false)]
    [InlineData("ani @example.com", false)]
    public void Emails_need_one_at_and_a_domain(string email, bool ok) =>
        Assert.Equal(ok, AccountRules.IsEmail(email));

    [Theory]
    [InlineData("Ani", true)]
    [InlineData("Անի ջան", true)] // spaces inside are fine for a shown name
    [InlineData("", false)]
    [InlineData(" Ani", false)]
    [InlineData("averyveryverylongname1234", false)]
    public void Shown_names_are_short_and_can_have_spaces(string name, bool ok) =>
        Assert.Equal(ok, AccountController.IsName(name));

    [Fact]
    public void A_sign_up_lists_every_problem_not_just_the_first()
    {
        Assert.Equal([AccountErrors.BadEmail, AccountErrors.BadUsername, AccountErrors.WeakPassword],
            AccountRules.SignUpProblems("nope", "a b", "short"));
        Assert.Equal([AccountErrors.BadUsername], AccountRules.SignUpProblems("ani@test.dev", "ab", "long enough"));
        Assert.Equal([AccountErrors.WeakPassword], AccountRules.SignUpProblems("ani@test.dev", "Արման_7", "        "));
        Assert.Empty(AccountRules.SignUpProblems(" ani@test.dev ", "Ani", "long enough"));
    }
}
