# Credential lifecycle

```mermaid
sequenceDiagram
    actor User
    participant Config as ConfigurationService
    participant Disk as Profile settings JSON
    participant Auth as AuthService
    participant API as Selected HTTPS server
    Config->>Disk: Read preferences (ignore legacy refresh field)
    Config->>Disk: Atomic sanitized replacement
    Note over Config,Disk: Failure aborts configuration construction
    User->>Config: Select validated HTTPS origin
    User->>Auth: Sign in
    Auth->>API: Login credentials over normal verified TLS
    API-->>Auth: Access and refresh credentials
    alt Session generation and origin still match
        Auth->>Config: Keep refresh credential in memory
        Auth->>Auth: Bind session to captured origin
    else Selection or session changed
        Auth->>Auth: Discard late response
    end
    User->>Auth: Log out
    Auth->>Auth: Increment generation; clear local credentials; cancel queued work
    Auth->>API: Best-effort revocation at original origin
    Note over Auth,API: A later response cannot clear a newer login
```

Refresh follows the same captured-origin/generation acceptance check and retains the existing refresh semaphore. Ordinary authenticated requests obtain a fresh origin-bound credential through the queued handler. Default authentication and authenticated transports do not follow redirects. Diagram source was inspected; a Mermaid renderer was unavailable.
