# Notification Data Structure

This document describes the additional data fields returned with each notification type. This data is used by the mobile application to redirect users to specific pages when they interact with notifications.

**Note:** All notifications also include `title` and `body` fields in the notification data payload, but these are primarily for display purposes. The fields documented below are for navigation and deep linking.

---

## Notification Types & Data Fields

### 1. NewMessage (Type: 1)
**Triggered when:** A user receives a new message in a chat conversation

**Data Fields:**
- `jobConnectionId` (string): The ID of the job connection where the message was sent
- `messageId` (string): The ID of the specific message

**Mobile Navigation:** Redirect to the chat screen for the specific job connection.

---

### 2. NewApplication (Type: 2)
**Triggered when:** An employer receives a new job application

**Data Fields:**
- `jobId` (string): The ID of the job that was applied to
- `applicationId` (string): The ID of the application

**Mobile Navigation:** Redirect to the application details screen or the list of applications for that job.

---

### 3. ApplicationAccepted (Type: 3)
**Triggered when:** An employer accepts a worker's application

**Data Fields:**
- `jobId` (string): The ID of the job
- `applicationId` (string): The ID of the accepted application
- `jobConnectionId` (string): The ID of the newly created job connection

**Mobile Navigation:** Redirect to the job connection details or chat screen to start communication.

---

### 4. ApplicationRejected (Type: 4)
**Triggered when:** An employer rejects a worker's application

**Data Fields:**
- `jobId` (string): The ID of the job
- `applicationId` (string): The ID of the rejected application

**Mobile Navigation:** Redirect to the application details or job details screen.

---

### 5. NewQuestion (Type: 5)
**Triggered when:** A worker posts a question about an employer's job

**Data Fields:**
- `jobId` (string): The ID of the job the question is about
- `questionId` (string): The ID of the question

**Mobile Navigation:** Redirect to the job details screen showing the Q&A section.

---

### 6. QuestionAnswered (Type: 6)
**Triggered when:** An employer answers a worker's question

**Data Fields:**
- `jobId` (string): The ID of the job
- `questionId` (string): The ID of the question that was answered
- `answerId` (string): The ID of the answer

**Mobile Navigation:** Redirect to the job details screen showing the specific question and answer.

---

### 7. JobConnectionCancelled (Type: 7)
**Triggered when:** Either party cancels a job connection

**Data Fields:**
- `jobConnectionId` (string): The ID of the cancelled job connection
- `jobId` (string): The ID of the job

**Mobile Navigation:** Redirect to the feedback screen where users can submit a report about their experience.

---

### 8. FeedbackReady (Type: 8)
**Triggered when:** Feedback becomes visible after both parties have submitted their feedback or the deadline has passed

**Data Fields:**
- `jobConnectionId` (string): The ID of the job connection
- `feedbackId` (string): The ID of the feedback received

**Mobile Navigation:** Redirect to the profile/ratings section to view the new feedback and updated rating.

---

## Data Type Notes

All data field values are stored as **strings** in the data dictionary, even though they represent integer IDs. Mobile applications should parse these strings to integers when needed.

## Example Notification Payload

```json
{
  "notification": {
    "title": "مبروك! تم قبول طلبك",
    "body": "تم قبول طلبك على وظيفة نجار!"
  },
  "data": {
    "title": "مبروك! تم قبول طلبك",
    "body": "تم قبول طلبك على وظيفة نجار!",
    "jobId": "123",
    "applicationId": "456",
    "jobConnectionId": "789"
  }
}
```

Note: The `title` and `body` are duplicated in the `data` section to ensure they're available when the app handles the notification data-only message.
