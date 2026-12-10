# Shared generator source

`.cs` files here are compiled into every generator project as source (ADR 0006); nothing here ships as its own assembly. Declare every type `internal`. Add a helper only when a Product needs it.
