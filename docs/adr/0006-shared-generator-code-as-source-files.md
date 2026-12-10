# Code shared between generators is compiled in as source, not referenced as a library

Helpers used by more than one generator live as `internal` source files under `src/Shared/` and are compiled into each generator assembly. A generator loaded by the compiler cannot simply depend on another assembly; a shared DLL would have to be packed into every Product's `analyzers/` folder and could clash across Products at load time. Source sharing ships nothing extra and keeps each generator self-contained.
