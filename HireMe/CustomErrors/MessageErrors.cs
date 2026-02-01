using HireMe.CustomResult;

namespace HireMe.CustomErrors
{
    public class MessageErrors
    {
        public static Error JobConnectionNotFound = new Error("JobConnectionNotFound", "The specified job connection does not exist.");
        public static Error JobConnectionNotActive = new Error("JobConnectionNotActive", "Cannot send message. The job connection is not active.");
        public static Error UnauthorizedMessage = new Error("UnauthorizedMessage", "You are not authorized to send messages in this job connection.");
        public static Error InteractionPeriodEnded = new Error("InteractionPeriodEnded", "Cannot send message. The interaction period has ended.");
        public static Error MessageNotFound = new Error("MessageNotFound", "The specified message does not exist.");
        public static Error EmptyMessageContent = new Error("EmptyMessageContent", "Message content cannot be empty.");
    }
}
