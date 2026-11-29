using System.Data.Common;
using library_management_system.Infrastructure;
using library_management_system.Models;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;

namespace library_management_system.Controllers;

public class LoansController(BookLoansContext dbContext, IOptions<Features> features) : Controller
{
	public async Task<IActionResult> Index(string? previous, int? returnedLoanId)
	{
		var loans = await dbContext.Loans
			.Include(l => l.LoanBooks)
			.Include(l => l.LoanMovies)
			.Include(l => l.LoanMusicDiscs)
			.OrderByDescending(l => l.LoanDate)
			.AsSplitQuery()
			.AsNoTracking()
			.ToListAsync(HttpContext.RequestAborted);

		ViewData["PreviousAction"] = previous;
		ViewData["ReturnedLoanId"] = returnedLoanId;

		return View(loans);
	}

	public async Task<IActionResult> Details(int id, string? previous, int? relationshipId)
	{
		var loan = await dbContext.Loans
			.Include(l => l.LoanBooks)
				.ThenInclude(lb => lb.Book)
			.Include(l => l.LoanMovies)
				.ThenInclude(lm => lm.Movie)
			.Include(l => l.LoanMusicDiscs)
				.ThenInclude(lmd => lmd.MusicDisc)
			.AsSingleQuery()
			.AsNoTracking()
			.FirstOrDefaultAsync(l => l.ID == id, HttpContext.RequestAborted);

		if (loan == null)
		{
			return NotFound();
		}

		ViewData["IsNewLoan"] = (loan.CreationDate.Date >= DateTime.Now.Date).ToString().ToLowerInvariant();
		ViewData["PreviousAction"] = previous;
		ViewData["RelationshipId"] = relationshipId;
		ViewData["ActiveTab"] = "Books";
		if (nameof(AddMovie).Equals(previous))
		{
			ViewData["ActiveTab"] = "Movies";
		}
		else if (nameof(AddMusicDisc).Equals(previous))
		{
			ViewData["ActiveTab"] = "MusicDiscs";
		}

		return View(loan);
	}

	public IActionResult New()
	{
		var loan = new Loan
		{
			LoanDate = DateTime.Now,
			DueDate = DateTime.Now.AddDays(features.Value.DefaultLoanDuration),
		};

		ViewData["DefaultLoanDuration"] = features.Value.DefaultLoanDuration;

		return View(loan);
	}

	public async Task<IActionResult> Edit(int loanId)
	{
		var loan = await dbContext.Loans
			.AsNoTracking()
			.FirstOrDefaultAsync(l => l.ID == loanId, HttpContext.RequestAborted);

		if (loan == null)
		{
			return NotFound();
		}

		ViewData["DefaultLoanDuration"] = features.Value.DefaultLoanDuration;

		return View(loan);
	}

	public async Task<IActionResult> Create(Loan loan)
	{
		if (!ModelState.IsValid)
		{
			return View(nameof(New), loan);
		}

		loan.CreationDate = DateTime.Now;
		var newlyCreatedLoan = dbContext.Loans.Add(loan);
		await dbContext.SaveChangesAsync(HttpContext.RequestAborted);

		return RedirectToAction(nameof(Details), new { id = newlyCreatedLoan.Entity.ID, previous = nameof(Create) });
	}

	public async Task<IActionResult> Update(Loan loan)
	{
		if (!ModelState.IsValid)
		{
			return View(nameof(Edit), loan);
		}

		var existingLoan = await dbContext.Loans
			.SingleAsync(l => l.ID == loan.ID, HttpContext.RequestAborted);

		existingLoan.LoanDate = loan.LoanDate;
		existingLoan.DueDate = loan.DueDate;
		existingLoan.ReturnDate = loan.ReturnDate;

		await dbContext.SaveChangesAsync(HttpContext.RequestAborted);

		return RedirectToAction(nameof(Details), new { id = existingLoan.ID, previous = nameof(Update) });
	}

	public async Task<IActionResult> AddBook(
		int loanId,
		int bookId)
	{
		var loan = await dbContext.Loans
			.Include(l => l.LoanBooks)
			.SingleAsync(l => l.ID == loanId, HttpContext.RequestAborted);

		if (loan.LoanBooks.Any(lb => lb.BookID == bookId))
		{
			return RedirectToAction(nameof(Details), new { id = loanId });
		}

		var loanBook = new LoanBook
		{
			LoanID = loan.ID,
			BookID = bookId
		};
		loan.LoanBooks.Add(loanBook);

		await dbContext.SaveChangesAsync(HttpContext.RequestAborted);

		return RedirectToAction(nameof(Details), new { id = loanId, previous = nameof(AddBook), relationshipId = loanBook.ID });
	}

	public async Task<IActionResult> AddMovie(
		int loanId,
		int movieId)
	{
		var loan = await dbContext.Loans
			.Include(l => l.LoanMovies)
			.SingleAsync(l => l.ID == loanId, HttpContext.RequestAborted);

		if (loan.LoanMovies.Any(lm => lm.MovieID == movieId))
		{
			return RedirectToAction(nameof(Details), new { id = loanId });
		}

		var loanMovie = new LoanMovie
		{
			LoanID = loan.ID,
			MovieID = movieId
		};
		loan.LoanMovies.Add(loanMovie);

		await dbContext.SaveChangesAsync(HttpContext.RequestAborted);

		return RedirectToAction(nameof(Details), new { id = loanId, previous = nameof(AddMovie), relationshipId = loanMovie.ID });
	}

	public async Task<IActionResult> AddMusicDisc(
		int loanId,
		int musicDiscId)
	{
		var loan = await dbContext.Loans
			.Include(l => l.LoanMusicDiscs)
			.SingleAsync(l => l.ID == loanId, HttpContext.RequestAborted);

		if (loan.LoanMusicDiscs.Any(lmd => lmd.MusicDiscID == musicDiscId))
		{
			return RedirectToAction(nameof(Details), new { id = loanId });
		}

		var loanMusicDisc = new LoanMusicDisc
		{
			LoanID = loan.ID,
			MusicDiscID = musicDiscId
		};
		loan.LoanMusicDiscs.Add(loanMusicDisc);
		await dbContext.SaveChangesAsync(HttpContext.RequestAborted);

		return RedirectToAction(nameof(Details), new { id = loanId, previous = nameof(AddMusicDisc), relationshipId = loanMusicDisc.ID });
	}

	public async Task<IActionResult> Return(int loanId)
	{
		var loan = await LoadLoanForReturn(loanId);
		if (loan == null)
		{
			return NotFound();
		}

		if (loan.ReturnDate != null)
		{
			TempData["LoanReturnError"] = "This loan has already been returned.";
			return RedirectToAction(nameof(Details), new { id = loanId });
		}

		return View(CreateReturnLoanViewModel(loan));
	}

	[HttpPost]
	[ValidateAntiForgeryToken]
	public async Task<IActionResult> ReviewReturn(ReturnLoanViewModel model)
	{
		var loan = await LoadLoanForReturn(model.LoanId);
		var validationError = ValidateReturnSubmission(model, loan);
		if (validationError != null)
		{
			if (loan == null)
			{
				return NotFound();
			}

			ModelState.AddModelError(string.Empty, validationError);
			PopulateReturnLoanViewModel(model, loan);
			if (loan.ReturnDate != null)
			{
				TempData["LoanReturnError"] = validationError;
				return RedirectToAction(nameof(Details), new { id = model.LoanId });
			}
			return View(nameof(Return), model);
		}

		model.Loan = loan!;
		if (model.CheckedCount == model.TotalCount && model.TotalCount > 0)
		{
			return await CompleteReturn(model);
		}

		model.ReturnAll = model.CheckedCount == 0;
		return View("ConfirmReturn", model);
	}

	[HttpPost]
	[ValidateAntiForgeryToken]
	public async Task<IActionResult> CancelReturn(ReturnLoanViewModel model)
	{
		var loan = await LoadLoanForReturn(model.LoanId);
		var validationError = ValidateReturnSubmission(model, loan);
		if (validationError != null)
		{
			if (loan == null)
			{
				return NotFound();
			}

			ModelState.AddModelError(string.Empty, validationError);
			PopulateReturnLoanViewModel(model, loan);
			if (loan.ReturnDate != null)
			{
				TempData["LoanReturnError"] = validationError;
				return RedirectToAction(nameof(Details), new { id = model.LoanId });
			}
		}

		PopulateReturnLoanViewModel(model, loan!);
		return View(nameof(Return), model);
	}

	[HttpPost]
	[ValidateAntiForgeryToken]
	public async Task<IActionResult> ConfirmReturn(ReturnLoanViewModel model)
	{
		if (model.ReturnAll)
		{
			var loan = await LoadLoanForReturn(model.LoanId);
			var validationError = ValidateReturnSubmission(model, loan);
			if (validationError == null && model.CheckedCount != 0)
			{
				validationError = "The return selection has changed. Please review the checklist again.";
			}

			if (validationError != null)
			{
				if (loan == null)
				{
					return NotFound();
				}

				ModelState.AddModelError(string.Empty, validationError);
				PopulateReturnLoanViewModel(model, loan);
				if (loan.ReturnDate != null)
				{
					TempData["LoanReturnError"] = validationError;
					return RedirectToAction(nameof(Details), new { id = model.LoanId });
				}
				return View(nameof(Return), model);
			}

			return await CompleteReturn(model);
		}

		await using var transaction = await dbContext.Database.BeginTransactionAsync(HttpContext.RequestAborted);
		var loanToReturn = await LoadLoanForReturn(model.LoanId);
		var error = ValidateReturnSubmission(model, loanToReturn);
		if (error == null && (model.CheckedCount == 0 || model.CheckedCount == model.TotalCount))
		{
			error = "The return selection has changed. Please review the checklist again.";
		}

		if (error != null)
		{
			await transaction.RollbackAsync(HttpContext.RequestAborted);
			if (loanToReturn == null)
			{
				return NotFound();
			}

			ModelState.AddModelError(string.Empty, error);
			PopulateReturnLoanViewModel(model, loanToReturn);
			if (loanToReturn.ReturnDate != null)
			{
				TempData["LoanReturnError"] = error;
				return RedirectToAction(nameof(Details), new { id = model.LoanId });
			}
			return View(nameof(Return), model);
		}

		try
		{
			var now = DateTime.Now;
			var updated = await dbContext.Loans
				.Where(l => l.ID == model.LoanId && l.ReturnDate == null)
				.ExecuteUpdateAsync(setters => setters.SetProperty(l => l.ReturnDate, now), HttpContext.RequestAborted);
			if (updated == 0)
			{
				await transaction.RollbackAsync(HttpContext.RequestAborted);
				TempData["LoanReturnError"] = "This loan has already been returned or changed. No items were moved.";
				return RedirectToAction(nameof(Details), new { id = model.LoanId });
			}

			var continuation = new Loan
			{
				LoanDate = now,
				DueDate = now.AddDays(features.Value.DefaultLoanDuration),
				CreationDate = now,
				LoanBooks = loanToReturn!.LoanBooks
					.Where(lb => !model.LoanBookIds.Contains(lb.ID))
					.Select(lb => new LoanBook { BookID = lb.BookID })
					.ToList(),
				LoanMovies = loanToReturn.LoanMovies
					.Where(lm => !model.LoanMovieIds.Contains(lm.ID))
					.Select(lm => new LoanMovie { MovieID = lm.MovieID })
					.ToList(),
				LoanMusicDiscs = loanToReturn.LoanMusicDiscs
					.Where(lmd => !model.LoanMusicDiscIds.Contains(lmd.ID))
					.Select(lmd => new LoanMusicDisc { MusicDiscID = lmd.MusicDiscID })
					.ToList()
			};
			dbContext.Loans.Add(continuation);

			await dbContext.SaveChangesAsync(HttpContext.RequestAborted);
			await transaction.CommitAsync(HttpContext.RequestAborted);
			return RedirectToAction(nameof(Details), new { id = continuation.ID, previous = "PartialReturn" });
		}
		catch (Exception ex) when (ex is DbUpdateException or DbException)
		{
			await transaction.RollbackAsync(HttpContext.RequestAborted);
			TempData["LoanReturnError"] = "The loan changed while it was being returned. No items were moved.";
			return RedirectToAction(nameof(Details), new { id = model.LoanId });
		}
	}

	[HttpPost]
	[ValidateAntiForgeryToken]
	public async Task<IActionResult> UndoReturn(int loanId)
	{
		var loan = await dbContext.Loans
			.FirstOrDefaultAsync(l => l.ID == loanId, HttpContext.RequestAborted);

		if (loan == null)
		{
			return NotFound();
		}

		loan.ReturnDate = null;
		await dbContext.SaveChangesAsync(HttpContext.RequestAborted);

		return RedirectToAction(nameof(Details), new { id = loanId });
	}

	private async Task<IActionResult> CompleteReturn(ReturnLoanViewModel model)
	{
		await using var transaction = await dbContext.Database.BeginTransactionAsync(HttpContext.RequestAborted);
		var loan = await LoadLoanForReturn(model.LoanId);
		var validationError = ValidateReturnSubmission(model, loan);
		if (validationError != null)
		{
			await transaction.RollbackAsync(HttpContext.RequestAborted);
			if (loan == null)
			{
				return NotFound();
			}

			TempData["LoanReturnError"] = validationError;
			if (loan.ReturnDate != null)
			{
				return RedirectToAction(nameof(Details), new { id = model.LoanId });
			}

			ModelState.AddModelError(string.Empty, validationError);
			PopulateReturnLoanViewModel(model, loan);
			return View(nameof(Return), model);
		}

		try
		{
			var now = DateTime.Now;
			var updated = await dbContext.Loans
				.Where(l => l.ID == model.LoanId && l.ReturnDate == null)
				.ExecuteUpdateAsync(setters => setters.SetProperty(l => l.ReturnDate, now), HttpContext.RequestAborted);

			if (updated == 0)
			{
				await transaction.RollbackAsync(HttpContext.RequestAborted);
				TempData["LoanReturnError"] = "This loan has already been returned or changed.";
				return RedirectToAction(nameof(Details), new { id = model.LoanId });
			}

			await transaction.CommitAsync(HttpContext.RequestAborted);
		}
		catch (Exception ex) when (ex is DbUpdateException or DbException)
		{
			await transaction.RollbackAsync(HttpContext.RequestAborted);
			TempData["LoanReturnError"] = "The loan changed while it was being returned. Please review it again.";
			return RedirectToAction(nameof(Details), new { id = model.LoanId });
		}

		return RedirectToAction(nameof(Index), new { previous = nameof(Return), returnedLoanId = model.LoanId });
	}

	private async Task<Loan?> LoadLoanForReturn(int loanId)
		=> await dbContext.Loans
			.Include(l => l.LoanBooks).ThenInclude(lb => lb.Book)
			.Include(l => l.LoanMovies).ThenInclude(lm => lm.Movie)
			.Include(l => l.LoanMusicDiscs).ThenInclude(lmd => lmd.MusicDisc)
			.AsSingleQuery()
			.AsNoTracking()
			.FirstOrDefaultAsync(l => l.ID == loanId, HttpContext.RequestAborted);

	private static ReturnLoanViewModel CreateReturnLoanViewModel(Loan loan)
		=> new()
		{
			LoanId = loan.ID,
			Loan = loan,
			ExpectedLoanBookIds = loan.LoanBooks.Select(lb => lb.ID).ToArray(),
			ExpectedLoanMovieIds = loan.LoanMovies.Select(lm => lm.ID).ToArray(),
			ExpectedLoanMusicDiscIds = loan.LoanMusicDiscs.Select(lmd => lmd.ID).ToArray()
		};

	private static void PopulateReturnLoanViewModel(ReturnLoanViewModel model, Loan loan)
	{
		model.Loan = loan;
		model.ExpectedLoanBookIds = loan.LoanBooks.Select(lb => lb.ID).ToArray();
		model.ExpectedLoanMovieIds = loan.LoanMovies.Select(lm => lm.ID).ToArray();
		model.ExpectedLoanMusicDiscIds = loan.LoanMusicDiscs.Select(lmd => lmd.ID).ToArray();
		model.LoanBookIds = model.LoanBookIds.Intersect(model.ExpectedLoanBookIds).ToArray();
		model.LoanMovieIds = model.LoanMovieIds.Intersect(model.ExpectedLoanMovieIds).ToArray();
		model.LoanMusicDiscIds = model.LoanMusicDiscIds.Intersect(model.ExpectedLoanMusicDiscIds).ToArray();
	}

	private static string? ValidateReturnSubmission(ReturnLoanViewModel model, Loan? loan)
	{
		if (loan == null)
		{
			return "The loan could not be found.";
		}

		if (loan.ReturnDate != null)
		{
			return "This loan has already been returned.";
		}

		var actualBookIds = loan.LoanBooks.Select(lb => lb.ID).ToHashSet();
		var actualMovieIds = loan.LoanMovies.Select(lm => lm.ID).ToHashSet();
		var actualMusicDiscIds = loan.LoanMusicDiscs.Select(lmd => lmd.ID).ToHashSet();
		if (!actualBookIds.SetEquals(model.ExpectedLoanBookIds)
			|| !actualMovieIds.SetEquals(model.ExpectedLoanMovieIds)
			|| !actualMusicDiscIds.SetEquals(model.ExpectedLoanMusicDiscIds))
		{
			return "The loan changed while you were reviewing it. Please review the updated checklist.";
		}

		model.LoanBookIds = model.LoanBookIds.Distinct().ToArray();
		model.LoanMovieIds = model.LoanMovieIds.Distinct().ToArray();
		model.LoanMusicDiscIds = model.LoanMusicDiscIds.Distinct().ToArray();
		if (model.LoanBookIds.Any(id => !actualBookIds.Contains(id))
			|| model.LoanMovieIds.Any(id => !actualMovieIds.Contains(id))
			|| model.LoanMusicDiscIds.Any(id => !actualMusicDiscIds.Contains(id)))
		{
			return "One or more selected items do not belong to this loan.";
		}

		return null;
	}

	public async Task<IActionResult> ConfirmDelete(int id)
	{
		var loan = await dbContext.Loans
			.AsNoTracking()
			.FirstOrDefaultAsync(l => l.ID == id, HttpContext.RequestAborted);

		if (loan == null)
		{
			return NotFound();
		}

		return View(loan);
	}

	[HttpPost]
	public async Task<IActionResult> Delete(int id)
	{
		var loanBooks = await dbContext.LoanBooks
			.Where(lb => lb.LoanID == id)
			.ToListAsync(HttpContext.RequestAborted);

		dbContext.LoanBooks.RemoveRange(loanBooks);

		var loanMovies = await dbContext.LoanMovies
			.Where(lm => lm.LoanID == id)
			.ToListAsync(HttpContext.RequestAborted);

		dbContext.LoanMovies.RemoveRange(loanMovies);

		var loanMusicDiscs = await dbContext.LoanMusicDiscs
			.Where(lmd => lmd.LoanID == id)
			.ToListAsync(HttpContext.RequestAborted);

		dbContext.LoanMusicDiscs.RemoveRange(loanMusicDiscs);

		var loan = await dbContext.Loans
			.SingleAsync(l => l.ID == id, HttpContext.RequestAborted);

		dbContext.Loans.Remove(loan);
		await dbContext.SaveChangesAsync(HttpContext.RequestAborted);

		return RedirectToAction(nameof(Index), new { previous = nameof(Delete) });
	}

	public async Task<IActionResult> ChooseLoanItems(int loanId)
	{
		var loan = await dbContext.Loans
			.Include(l => l.LoanBooks)
				.ThenInclude(lb => lb.Book)
			.Include(l => l.LoanMovies)
				.ThenInclude(lm => lm.Movie)
			.Include(l => l.LoanMusicDiscs)
				.ThenInclude(lmd => lmd.MusicDisc)
			.AsSingleQuery()
			.AsNoTracking()
			.FirstOrDefaultAsync(l => l.ID == loanId, HttpContext.RequestAborted);

		if (loan == null)
		{
			return NotFound();
		}

		return View(nameof(ChooseLoanItems), loan);
	}

	[HttpPost]
	public async Task<IActionResult> DeleteItems(DeleteItemsViewModel model)
	{
		if (model.LoanBookIds?.Length > 0)
		{
			var loanBooksToDelete = await dbContext.LoanBooks
				.Where(lb => model.LoanBookIds.Contains(lb.ID))
				.ToListAsync(HttpContext.RequestAborted);

			dbContext.LoanBooks.RemoveRange(loanBooksToDelete);
		}

		if (model.LoanMovieIds?.Length > 0)
		{
			var loanMoviesToDelete = await dbContext.LoanMovies
				.Where(lm => model.LoanMovieIds.Contains(lm.ID))
				.ToListAsync(HttpContext.RequestAborted);

			dbContext.LoanMovies.RemoveRange(loanMoviesToDelete);
		}

		if (model.LoanMusicDiscIds?.Length > 0)
		{
			var loanMusicDiscsToDelete = await dbContext.LoanMusicDiscs
				.Where(lmd => model.LoanMusicDiscIds.Contains(lmd.ID))
				.ToListAsync(HttpContext.RequestAborted);

			dbContext.LoanMusicDiscs.RemoveRange(loanMusicDiscsToDelete);
		}

		await dbContext.SaveChangesAsync(HttpContext.RequestAborted);

		// Redirect back to the loan details page
		return RedirectToAction(nameof(Details), new { id = model.LoanId, previous = nameof(DeleteItems) });
	}
}
