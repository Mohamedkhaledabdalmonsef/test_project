# SignalR Real-Time Communication - Connection Guide

## ✅ Implementation Complete

Your real-time system uses:
1. **SignalR ChatHub** (`/chathub`) - Real-time chat messaging only
2. **Firebase Cloud Messaging (FCM)** - All push notifications

---

## 🏗️ Architecture Overview

### Notification Delivery Strategy
All notifications are delivered via **FCM (Firebase Cloud Messaging)**:
- New messages (when user is not viewing the chat)
- Application status changes (accepted/rejected)
- New questions on your jobs
- Question answers
- Job connection cancellations
- Feedback availability

**Why FCM instead of SignalR for notifications?**
- ✅ Works when app is backgrounded or closed
- ✅ Platform-native notification handling (Android/iOS)
- ✅ Better battery efficiency
- ✅ Reliable delivery with retry mechanism
- ✅ No need to maintain persistent connection for notifications

### Chat System
SignalR is used **exclusively for real-time chat messaging**:
- Instant message delivery when user is in the chat
- Real-time read receipts
- Group-based messaging per job connection

**Smart Message Notifications:**
- If recipient is **actively viewing the chat**: Message delivered via SignalR only
- If recipient is **NOT in the chat**: Message delivered via SignalR + FCM notification
- Chat presence tracking ensures users don't get redundant notifications

---

## 🔔 Notification System (FCM)

### Overview
All notifications are sent via Firebase Cloud Messaging to ensure reliable delivery across all app states.

### Notification Types

| Type | Value | Description |
|------|-------|-------------|
| NewMessage | 1 | New chat message (when not in chat) |
| NewApplication | 2 | Worker applied to your job |
| ApplicationAccepted | 3 | Your application was accepted |
| ApplicationRejected | 4 | Your application was not accepted |
| NewQuestion | 5 | Someone asked about your job |
| QuestionAnswered | 6 | Employer answered your question |
| JobConnectionCancelled | 7 | Job connection was cancelled |
| FeedbackReady | 8 | Feedback is now visible |

### Device Registration

Before receiving push notifications, register the device FCM token:

```javascript
// Register device token
POST /Notifications/register-device
Headers: { "Authorization": "Bearer YOUR_JWT_TOKEN" }
Body: { "fcmToken": "device_fcm_token_here" }
```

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
```

### Android FCM Setup (Kotlin)

```kotlin
// In your FirebaseMessagingService
class MyFirebaseMessagingService : FirebaseMessagingService() {
    
    // Called when FCM token is refreshed
    override fun onNewToken(token: String) {
        super.onNewToken(token)
        
        // Register token with backend
        registerTokenWithBackend(token)
    }
    
    // Called when message is received
    override fun onMessageReceived(remoteMessage: RemoteMessage) {
        super.onMessageReceived(remoteMessage)
        
        // Extract notification data
        val title = remoteMessage.notification?.title
        val body = remoteMessage.notification?.body
        val data = remoteMessage.data
        
        // Handle notification action based on type
        when (data["type"]?.toIntOrNull()) {
            1 -> navigateToChat(data["jobConnectionId"])
            2, 3, 4 -> navigateToApplications()
            5, 6 -> navigateToQuestions()
            // ... handle other types
        }
    }
    
    private fun registerTokenWithBackend(token: String) {
        val api = RetrofitClient.notificationApi
        api.registerDevice(RegisterDeviceRequest(token))
            .enqueue(object : Callback<Unit> {
                override fun onResponse(call: Call<Unit>, response: Response<Unit>) {
                    Log.d("FCM", "Token registered successfully")
                }
                override fun onFailure(call: Call<Unit>, t: Throwable) {
                    Log.e("FCM", "Failed to register token", t)
                }
            })
    }
}
```

### iOS FCM Setup (Swift)

```swift
import FirebaseMessaging

class AppDelegate: UIResponder, UIApplicationDelegate, MessagingDelegate {
    
    func application(_ application: UIApplication, 
                     didFinishLaunchingWithOptions launchOptions: [UIApplication.LaunchOptionsKey: Any]?) -> Bool {
        
        // Configure Firebase
        FirebaseApp.configure()
        
        // Set FCM delegate
        Messaging.messaging().delegate = self
        
        // Request notification permissions
        UNUserNotificationCenter.current().requestAuthorization(options: [.alert, .sound, .badge]) { granted, _ in
            guard granted else { return }
            DispatchQueue.main.async {
                application.registerForRemoteNotifications()
            }
        }
        
        return true
    }
    
    // Called when FCM token is refreshed
    func messaging(_ messaging: Messaging, didReceiveRegistrationToken fcmToken: String?) {
        guard let token = fcmToken else { return }
        
        // Register with backend
        registerTokenWithBackend(token)
    }
    
    private func registerTokenWithBackend(_ token: String) {
        let url = URL(string: "https://yourapi.com/Notifications/register-device")!
        var request = URLRequest(url: url)
        request.httpMethod = "POST"
        request.setValue("Bearer \(jwtToken)", forHTTPHeaderField: "Authorization")
        request.setValue("application/json", forHTTPHeaderField: "Content-Type")
        
        let body = ["fcmToken": token]
        request.httpBody = try? JSONSerialization.data(withJSONObject: body)
        
        URLSession.shared.dataTask(with: request).resume()
    }
}
```

### React Native / Expo FCM Setup

```javascript
import messaging from '@react-native-firebase/messaging';

// Request permission
async function requestUserPermission() {
  const authStatus = await messaging().requestPermission();
  const enabled =
    authStatus === messaging.AuthorizationStatus.AUTHORIZED ||
    authStatus === messaging.AuthorizationStatus.PROVISIONAL;

  if (enabled) {
    const token = await messaging().getToken();
    await registerDeviceToken(token);
  }
}

// Register token with backend
async function registerDeviceToken(fcmToken) {
  await fetch('https://yourapi.com/Notifications/register-device', {
    method: 'POST',
    headers: {
      'Authorization': `Bearer ${jwtToken}`,
      'Content-Type': 'application/json',
    },
    body: JSON.stringify({ fcmToken }),
  });
}

// Handle foreground messages
messaging().onMessage(async remoteMessage => {
  console.log('FCM Message:', remoteMessage);
  
  // Show in-app notification
  showInAppNotification(remoteMessage.notification.title, remoteMessage.notification.body);
  
  // Update badge count
  updateNotificationBadge();
});

// Handle background/quit state messages
messaging().setBackgroundMessageHandler(async remoteMessage => {
  console.log('Background FCM Message:', remoteMessage);
});
```

### Best Practices

1. **Token Management**:
   - Register FCM token on app startup
   - Re-register when token refreshes (Firebase handles this automatically)
   - Backend automatically removes invalid tokens

2. **Notification Handling**:
   - Parse the `data` payload for navigation context
   - Update notification badge on receive
   - Handle both foreground and background states

3. **Offline Strategy**:
   - FCM handles delivery when app is offline
   - When user opens app, fetch missed notifications via GET /Notifications

4. **Data Payload**:
   - Notifications include `data` field with context (jobConnectionId, messageId, etc.)
   - Use this to navigate to the relevant screen when notification is tapped

---

## 💬 ChatHub - Real-Time Messaging

### Overview
SignalR ChatHub handles real-time chat messages between workers and employers in active job connections.

**Chat Room Presence Tracking:**
- Backend tracks which users are actively viewing which chats
- Smart notifications only sent when recipient is NOT in the chat
- Prevents redundant notifications for messages already seen in real-time

### Connection Management

#### When to Connect:
- ✅ User opens a specific chat screen
- ✅ Call `JoinChat(jobConnectionId)` after connecting

#### When to Disconnect:
- ✅ User closes the chat screen
- ✅ Call `LeaveChat(jobConnectionId)` before disconnecting

### JavaScript/TypeScript (Web/React Native)

```javascript
import * as signalR from "@microsoft/signalr";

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
    //   isMine: false,  // always false for received messages
    //   senderId: "user_id_here"
    // }
    
    // Update your UI here
    displayMessage(message);
});

// Listen for read receipts
connection.on("MarkChatMessagesAsRead", (messageIds) => {
    console.log("Messages marked as read:", messageIds);
    // Update UI to show messages as read (blue checkmarks)
    markMessagesAsRead(messageIds);
});

// Start connection and join the chat room
connection.start()
    .then(() => {
        console.log("Connected to chat!");
        
        // IMPORTANT: Join the specific chat room
        return connection.invoke("JoinChat", jobConnectionId);
    })
    .then(() => {
        console.log(`Joined chat room for job connection ${jobConnectionId}`);
    })
    .catch(err => console.error("Connection failed:", err));

// When user leaves the chat screen
function leaveChatScreen() {
    connection.invoke("LeaveChat", jobConnectionId)
        .then(() => {
            console.log("Left chat room");
            connection.stop();
        });
}

// To send a message, use your existing POST /Messages endpoint
async function sendMessage(jobConnectionId, content) {
    const response = await fetch("https://yourapi.com/Messages", {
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
    // The receiver will automatically get it via SignalR (if in chat) or FCM (if not)
}
```

### Android (Kotlin)

```kotlin
// Add dependency: implementation("com.microsoft.signalr:signalr:7.0.0")

val token = "YOUR_JWT_TOKEN"
val jobConnectionId = 42

val hubConnection = HubConnectionBuilder.create("https://yourapi.com/chathub?access_token=$token")
    .build()

// Listen for messages
hubConnection.on("ReceiveChatMessage", { message ->
    runOnUiThread {
        displayMessage(message)
    }
}, ChatMessageResponse::class.java)

// Listen for read receipts
hubConnection.on("MarkChatMessagesAsRead", { messageIds ->
    runOnUiThread {
        markMessagesAsRead(messageIds)
    }
}, Array<Int>::class.java)

// Start connection and join chat
hubConnection.start().blockingAwait()
hubConnection.invoke("JoinChat", jobConnectionId).blockingAwait()

// When leaving chat
override fun onDestroy() {
    super.onDestroy()
    hubConnection.invoke("LeaveChat", jobConnectionId).blockingAwait()
    hubConnection.stop().blockingAwait()
}
```

### iOS (Swift)

```swift
// Add dependency: pod 'SignalRClient'

let token = "YOUR_JWT_TOKEN"
let jobConnectionId = 42

let connection = HubConnectionBuilder(url: URL(string: "https://yourapi.com/chathub?access_token=\(token)")!)
    .build()

// Listen for messages
connection.on(method: "ReceiveChatMessage") { (message: ChatMessageResponse) in
    DispatchQueue.main.async {
        self.displayMessage(message)
    }
}jobConnectionId = 1; // Use a real job connection ID

const connection = new signalR.HubConnectionBuilder()
    .withUrl("https://localhost:7XXX/chathub?access_token=" + token)
    .build();

connection.on("ReceiveChatMessage", (msg) => {
    console.log("📩 Message received:", msg);
});

connection.start()
    .then(() => {
        console.log("✅ Connected!");
        return connection.invoke("JoinChat", jobConnectionId);
    })
    .then(() => {
        console.log(`✅ Joined chat room ${jobConnectionId}`);
    });
```

4. Send a message using your POST /Messages endpoint
5. Watch the console for real-time delivery

---

## Important Notes

1. **Connection Lifecycle**: 
   - Connect to ChatHub when user opens a chat screen
   - Call `JoinChat(jobConnectionId)` after connecting
   - Call `LeaveChat(jobConnectionId)` before disconnecting
   - This enables smart notifications (FCM only sent when user is NOT in chat)

2. **Reconnection**: The `.withAutomaticReconnect()` option handles network interruptions automatically.

3. **Offline Handling**: If the receiver is offline or not in chat, they receive FCM notification. Messages are always saved to database.

4. **Security**: 
   - The token is read from query string for `/chathub` endpoint only
   - All other endpoints use the Authorization header
   - Connection is authenticated - users can only access their own chats

5. **IsMine Flag**: 
   - In SignalR received messages: Always `false` (it's the other person's message)
   - In GET /Messages endpoint: Calculated correctly (`true` if you sent it)

6. **Smart Notifications**:
   - Users joined to a chat room do NOT receive FCM notifications for new messages
   - Users NOT in the chat room receive FCM notifications
   - This prevents redundant notifications for messages already seen in real-time

---

## Architecture Components

### Backend Services

1. **ChatPresenceService** (`Services/ChatPresenceService.cs`)
   - Tracks which users are actively viewing which chats
   - Uses memory cache with sliding expiration (10 minutes)
   - Methods: `JoinChatRoom`, `LeaveChatRoom`, `IsUserInChatRoom`

2. **NotificationService** (`Services/NotificationService.cs`)
   - Sends all notifications via FCM
   - Stores notifications in database for history
   - Automatically handles invalid FCM tokens

3. **MessageService** (`Services/IMessageService.cs`)
   - Sends messages via SignalR to chat group
   - Checks chat presence before sending FCM notification
   - Only sends FCM if recipient is not viewing the chat

4. **ChatHub** (`Hubs/ChatHub.cs`)
   - Manages SignalR connections and chat groups
   - Updates chat presence tracking on Join/Leave
   - Broadcasts messages to group members

### Client Responsibilities

1. **FCM Token Registration**: Register device token on app startup
2. **ChatHub Connection**: Connect when opening a chat, disconnect when leaving
3. **Join/Leave Chat Rooms**: Call `JoinChat`/`LeaveChat` methods appropriately
4. **Handle Both Delivery Methods**: 
   - Real-time messages via SignalR when in chat
   - Push notifications via FCM when not in chat

---

## Next Steps (Optional Enhancements)

Once this is working, you can add:
- ✨ Typing indicators ("Ahmed is typing...")
- 🟢 Online/offline presence status
- 🗑️ Message deletion
- 📎 File attachments

But for now, your real-time system is complete and production-ready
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
