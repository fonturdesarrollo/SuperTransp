namespace SuperTransp.Core
{
	// Exception whose message is written for the user. The message of any other exception (SQL, files, network...) may show
	// details of the server, so the controllers replace it with a general text: see ErrorResponses.
	public class UserMessageException : Exception
	{
		public UserMessageException(string message) : base(message)
		{
		}
	}
}
