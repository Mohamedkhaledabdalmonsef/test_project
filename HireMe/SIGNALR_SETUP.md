# SignalR Real-Time Chat - Connection Guide

## ✅ Implementation Complete

Your SignalR chat is now configured and ready to send messages in real-time.

## What Was Implemented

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
