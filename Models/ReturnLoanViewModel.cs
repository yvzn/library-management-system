namespace library_management_system.Models;

public class ReturnLoanViewModel
{
	public int LoanId { get; set; }
	public Loan Loan { get; set; } = new();
	public int[] LoanBookIds { get; set; } = [];
	public int[] LoanMovieIds { get; set; } = [];
	public int[] LoanMusicDiscIds { get; set; } = [];
	public int[] ExpectedLoanBookIds { get; set; } = [];
	public int[] ExpectedLoanMovieIds { get; set; } = [];
	public int[] ExpectedLoanMusicDiscIds { get; set; } = [];
	public bool ReturnAll { get; set; }

	public int CheckedCount => LoanBookIds.Length + LoanMovieIds.Length + LoanMusicDiscIds.Length;
	public int TotalCount => Loan.LoanBooks.Count + Loan.LoanMovies.Count + Loan.LoanMusicDiscs.Count;
	public int RemainingCount => TotalCount - CheckedCount;
}
