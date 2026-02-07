# SignalR Real-Time Communication - Connection Guide

## ✅ Implementation Complete

Your SignalR system is now configured with two hubs:
1. **ChatHub** (`/chathub`) - Real-time chat messaging
2. **RealtimeHub** (`/realtimehub`) - Real-time notifications

---

## 🔔 RealtimeHub - Notification System

### Overview
The RealtimeHub provides real-time push notifications for important events:
- New messages (when not in chat)
- Application status changes (accepted/rejected)
- New questions on your jobs
- Question answers
- Job connection cancellations
- Feedback availability

### How It Works
1. **Online Users**: Receive instant notifications via SignalR
2. **Offline Users**: System stores notifications in database + sends FCM push (when implemented)
3. **User Presence**: Automatically tracks online/offline status based on connection

### Connection Example (JavaScript)

```javascript
import * as signalR from "@microsoft/signalr";

const token = "YOUR_JWT_TOKEN_HERE";

// Create notification connection
const notificationConnection = new signalR.HubConnectionBuilder()
    .withUrl("https://yourapi.com/realtimehub?access_token=" + token)
    .withAutomaticReconnect()
    .build();

// Listen for notifications
notificationConnection.on("ReceiveNotification", (notification) => {
    console.log("🔔 New notification:", notification);
    // notification structure:
    // {
    //   id: 123,
    //   type: 1,  // NotificationType enum value
    //   title: "Application Accepted",
    //   body: "Your application for Web Developer has been accepted!",
    //   data: "{\"jobId\":\"5\",\"applicationId\":\"42\"}",  // JSON string
    //   relatedEntityId: 42,
    //   isRead: false,
    //   createdAt: "2026-02-07T10:30:00Z"
    // }
    
    // Show notification in UI
    showNotificationToast(notification);
    updateNotificationBadge();
});

// Start connection
notificationConnection.start()
    .then(() => {
        console.log("✅ Connected to RealtimeHub!");
        // Optional: Check online status
        notificationConnection.invoke("GetOnlineStatus").then(isOnline => {
            console.log("Am I online?", isOnline);
        });
    })
    .catch(err => console.error("Connection failed:", err));
```

### Notification Types

| Type | Value | Description |
|------|-------|-------------|
| NewMessage | 1 | New chat message received |
| NewApplication | 2 | Worker applied to your job |
| ApplicationAccepted | 3 | Your application was accepted |
| ApplicationRejected | 4 | Your application was not accepted |
| NewQuestion | 5 | Someone asked about your job |
| QuestionAnswered | 6 | Employer answered your question |
| JobConnectionCancelled | 7 | Job connection was cancelled |
| FeedbackReady | 8 | Feedback is now visible |

### Notification API Endpoints

```javascript
// Get notification history (paginated)
GET /Notifications?pageNumber=1&pageSize=20

// Mark single notification as read
POST /Notifications/{id}/read

// Mark all notifications as read
POST /Notifications/read-all

// Get unread count (for badges)
GET /Notifications/unread-count

// Register device token for push notifications (future FCM)
POST /Notifications/register-device
Body: { "fcmToken": "device_token_here" }
```

### Android Example (Kotlin)

```kotlin
val token = "YOUR_JWT_TOKEN"
val notificationHub = HubConnectionBuilder
    .create("https://yourapi.com/realtimehub?access_token=$token")
    .build()

// Listen for notifications
notificationHub.on("ReceiveNotification", { notification ->
    runOnUiThread {
        showNotification(notification.title, notification.body)
        updateBadgeCount()
    }
}, NotificationResponse::class.java)

notificationHub.start().blockingAwait()
```

### iOS Example (Swift)

```swift
let token = "YOUR_JWT_TOKEN"
let notificationHub = HubConnectionBuilder(
    url: URL(string: "https://yourapi.com/realtimehub?access_token=\(token)")!
).build()

notificationHub.on(method: "ReceiveNotification") { (notification: NotificationResponse) in
    DispatchQueue.main.async {
        self.showNotification(notification.title, notification.body)
        self.updateBadge()
    }
}

notificationHub.start()
```

### Best Practices

1. **Connection Management**: 
   - Connect to RealtimeHub on app startup (not just chat screen)
   - Keep connection alive while app is in foreground
   - Gracefully disconnect on logout

2. **Notification Handling**:
   - Parse the `data` JSON field for context-specific actions
   - Use `relatedEntityId` to navigate to relevant screens
   - Update notification badge counter on receive

3. **Offline Strategy**:
   - When user reconnects, fetch missed notifications via GET /Notifications
   - Compare last received notification ID to detect gaps

4. **FCM Integration (Future)**:
   - Register device token via POST /Notifications/register-device
   - Handle FCM when app is in background/closed
   - Use RealtimeHub when app is in foreground

---

## 💬 ChatHub - Real-Time Messaging

### Overview
The ChatHub handles real-time chat messages between workers and employers in active job connections.

### 1. **CustomUserIdProvider** (`HireMe/Hubs/CustomUserIdProvider.cs`)
- Maps JWT `NameIdentifier` claim to SignalR User ID
- Enables targeting specific users with `Clients.User(userId)`

### 2. **JWT Configuration for WebSockets** (`Program.cs`)
- Added `OnMessageReceived` event to read `access_token` from query string
- WebSocket connections can now authenticate with JWT
- Only applies to `/chathub` endpoint for security

### 3. **Bug Fix** (`MessageService.cs`)
- Fixed: `IsMine = false` for receiver (was incorrectly `false` in comment but correct in code)
- Fixed typo: `reciverId` → `receiverId`

---

## How to Connect from Client

### JavaScript/TypeScript (Web/React Native)

```javascript
import * as signalR from "@microsoft/signalr";

// Get JWT token from your authentication
const token = "YOUR_JWT_TOKEN_HERE";

// Create connection
const connection = new signalR.HubConnectionBuilder()
    .withUrl("https://yourapi.com/chathub?access_token=" + token)
    .withAutomaticReconnect()
    .build();

// Listen for incoming messages
connection.on("ReceiveChatMessage", (message) => {
    console.log("New message received:", message);
    // message structure:
    // {
    //   id: 123,
    //   content: "Hello!",
    //   sentAt: "2026-02-02T10:30:00Z",
    //   isRead: false,
    //   readAt: null,
    //   isMine: false  // always false for received messages
    // }
    
    // Update your UI here
    displayMessage(message);
});

// Start connection
connection.start()
    .then(() => console.log("Connected to chat!"))
    .catch(err => console.error("Connection failed:", err));

// To send a message, use your existing POST /Messages endpoint
async function sendMessage(jobConnectionId, content) {
    await fetch("https://yourapi.com/Messages", {
        method: "POST",
        headers: {
            "Content-Type": "application/json",
            "Authorization": `Bearer ${token}`
        },
        body: JSON.stringify({
            jobConnectionId: jobConnectionId,
            content: content
        })
    });
    // The receiver will automatically get it via SignalR
}
```

### Android (Kotlin)

```kotlin
// Add dependency: implementation("com.microsoft.signalr:signalr:7.0.0")

val token = "YOUR_JWT_TOKEN"
val hubConnection = HubConnectionBuilder.create("https://yourapi.com/chathub?access_token=$token")
    .build()

// Listen for messages
hubConnection.on("ReceiveChatMessage", { message ->
    // Handle incoming message
    runOnUiThread {
        displayMessage(message)
    }
}, ChatMessageResponse::class.java)

// Start connection
hubConnection.start().blockingAwait()
```

### iOS (Swift)

```swift
// Add dependency: pod 'SignalRClient'

let token = "YOUR_JWT_TOKEN"
let connection = HubConnectionBuilder(url: URL(string: "https://yourapi.com/chathub?access_token=\(token)")!)
    .build()

// Listen for messages
connection.on(method: "ReceiveChatMessage") { (message: ChatMessageResponse) in
    DispatchQueue.main.async {
        self.displayMessage(message)
    }
}

// Start connection
connection.start()
```

---

## Testing the Connection

### Using Browser Console (Quick Test)

1. Open your application and get your JWT token
2. Open browser console (F12)
3. Run:

```javascript
const token = "PASTE_YOUR_TOKEN_HERE";
const connection = new signalR.HubConnectionBuilder()
    .withUrl("https://localhost:7XXX/chathub?access_token=" + token)
    .build();

connection.on("ReceiveChatMessage", (msg) => {
    console.log("📩 Message received:", msg);
});

connection.start().then(() => console.log("✅ Connected!"));
```

4. Send a message using your POST /Messages endpoint
5. Watch the console for real-time delivery

---

## Important Notes

1. **Connection Lifecycle**: When the user opens the chat screen, start the connection. When they leave, stop it with `connection.stop()`.

2. **Reconnection**: The `.withAutomaticReconnect()` option handles network interruptions automatically.

3. **Offline Handling**: If the receiver is offline, the message is still saved to the database. They'll see it when they call GET /Messages/{jobConnectionId}.

4. **Security**: 
   - The token is only read from query string for `/chathub` endpoint
   - All other endpoints still use the Authorization header
   - Connection is authenticated - users can only receive messages for their own user ID

5. **IsMine Flag**: 
   - In SignalR received messages: Always `false` (it's the other person's message)
   - In GET /Messages endpoint: Calculated correctly (`true` if you sent it)

---

## Next Steps (Optional Enhancements)

Once this is working, you can add:
- ✨ Typing indicators ("Ahmed is typing...")
- ✅ Read receipts (blue checkmarks)
- 🟢 Online/offline presence
- 🔔 Push notifications for offline users

But for now, your real-time messaging is ready to use! 🚀
