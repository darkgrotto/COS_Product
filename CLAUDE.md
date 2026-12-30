# CLAUDE.md - Product (CountOrSell)

## Critical Code Standards
- Use standard hyphens (-) only in all code, comments, configuration, and content. Em-dashes, en-dashes, and similar Unicode dash characters are never acceptable and will cause errors. Applies to every file in this repo without exception.
- Use the most specific and strongly-typed approach for all data fields, structures, and formats - prefer explicit types and constrained formats over loose strings wherever possible.
- Use secure programming methods and create tests that are security-specific for all user input paths.

## Identifier Formats and Validation
These patterns apply everywhere - validation, storage, display, documentation, and examples.

**Set code:** `^[a-z0-9]{3,4}$` - stored lowercase (e.g. "eoe", "3ed"), displayed uppercase in all UI (e.g. "EOE"). Never accept or store a set code as a display name.

**Card identifier:** `^[a-z0-9]{3,4}[0-9]{3,4}[a-z]?$`
- Numeric suffix: zero-padded to 3 digits for 001-999; 4 digits unpadded for 1000-9999. A 4-digit suffix must be >= 1000 ("0123" is never valid).
- Optional single trailing lowercase letter for letter-suffixed collector numbers (e.g. "pala001a", "pala001b"). Cards differing only by trailing letter are distinct.
- Three letters are permanently reserved as synthetic mappings for Scryfall collector number special character suffixes. Real collector number letters are always ASCII letters other than these three:
  - "x" -> dagger (†). e.g. DRK/77† -> "drk077x"
  - "y" -> phi (Φ). e.g. SLD/633Φ -> "sld633y"
  - "z" -> star (★). e.g. set/001★ -> "set001z"
- Stored lowercase always (e.g. "eoe019", "eoe1234", "pala001a", "drk077x"); displayed uppercase in all UI.
- Valid examples: "eoe019", "eoe999", "eoe1234", "3ed019", "pala001a", "pala001b", "drk077x", "arn002x", "sld633y"

## What This Repo Is
The self-hostable CountOrSell product - a web application for tracking collectible card game collections, sealed product inventory, serialized cards, and graded/slabbed cards. Includes market value tracking, collection metrics, and wishlist functionality.

Purposes: (1) Collection tracking (cards, sealed product, serialized cards, slabs), (2) Market value and profit/loss tracking, (3) Collection metrics and set completion, (4) Wishlist management, (5) Receiving and applying content updates from countorsell.com.

## What This Repo Is NOT
- Not the Admin Backend - no canonical data authoring, submission review, or publishing
- Not the Website - does not serve public content or handle community submissions
- Not a data authority - all canonical content comes from update packages published by the Admin Backend
- Not responsible for layer resolution - always receives fully resolved flat data, never applies layer logic
- Not connected to the Admin Backend directly - update source is countorsell.com only, no custom sources

## Related Repos
- Website: https://www.github.com/darkgrotto/COS_Website - source of update manifests and packages; destination for community submissions
- Admin Backend: https://www.github.com/darkgrotto/COS_Backend - authors and publishes all canonical content; not directly accessible to Product instance users

## Do Not
- Do not hardcode treatment values - always reference the treatments table received in update packages
- Do not add layer resolution logic - the Product always receives a fully resolved flat view
- Do not add a custom update source option - countorsell.com is the only valid update source
- Do not expose Admin Backend access to Product users
- Do not introduce iOS/Android or React Native dependencies
- Do not use SQLite - PostgreSQL only
- Do not use em-dashes or special dash characters anywhere
- Do not hardcode sealed product category or sub-type slugs or display names; always reference the taxonomy reference tables received in update packages
- Do not display taxonomy slugs in the UI; always use display_name values from the reference tables
- Do not add an is_active or current flag to taxonomy entries; current vs. legacy product type distinction is not modeled

---

## Tech Stack
- Runtime: dotnet with React
- Database: PostgreSQL
- Containerization: Docker Compose (managed, no fallback to single-container SQLite)
- Authentication: local accounts plus OAuth via Google, Microsoft (Live and Entra ID), and GitHub
- TCGPlayer pricing: direct API (user or admin-supplied key, CountOrSell does not proxy this connection)
- CI/CD: GitHub Actions
- IaC: Terraform with provider-native state storage

---

## Deployment Types

Supported targets: Azure (App Service, Azure Database for PostgreSQL, Azure Blob Storage, Azure Key Vault), AWS (App Runner, Amazon RDS for PostgreSQL, AWS S3, AWS Secrets Manager), GCP (Cloud Run, Cloud SQL for PostgreSQL, Google Cloud Storage, Google Secret Manager), Docker Compose.

Linode is not a supported deployment target. Do not prevent adding it later architecturally.

| | Azure | AWS | GCP | Docker |
|---|---|---|---|---|
| Compute | App Service | App Runner | Cloud Run | Docker Compose |
| SSL | App Service native | App Runner via ACM | Cloud Run native HTTPS | Self-signed (wizard) |
| Secrets | Key Vault | Secrets Manager | Secret Manager | Env vars in .env |
| Backup default | Azure Blob | S3 | GCS | Local or any configured |
| TF state | Azure Blob | S3 | GCS | - |

User can configure any supported backup destination regardless of deployment provider. Wizard defaults to provider-native but does not require it. No cross-provider Terraform state dependency.

### Docker Compose Services
Generated Compose file includes: Product application container, PostgreSQL container with named volume, Nginx reverse proxy for SSL termination, backup container with scheduled task. The Compose file is managed and regenerated by wizard if changes are needed. Users do not edit it directly. A generated update.sh script is provided for application version updates. No Docker socket access from within any container.

### Instance Branding
Text only (instance name). Appears in: page title, header, browser tab. Configured during first-run wizard. No logo or image branding in initial implementation.

---

## First-Run Wizard

The wizard collects all configuration needed for deployment and executes with minimal further interaction. For cloud deployments, it checks for a valid cloud login then provisions and builds everything automatically.

### Wizard Sequence
1. Deployment type selection (Azure, AWS, GCP, Docker)
2. Prerequisite detection: install automatically where possible; error with detailed instructions if required dependency cannot be auto-installed (e.g. Docker Desktop); do not proceed until all prerequisites are met
3. Docker image registry prompt (Docker deployments only, default: ghcr.io/darkgrotto)
4. Environment-specific configuration (cloud): verify active cloud login; auto-detect account details (subscription, tenant, project); collect resource naming choices; Terraform state storage is created automatically by wizard during deployment
5. Hosting preferences: subdomain configuration, port selection
6. SSL certificate generation (self-signed)
7. Instance branding: instance name (text only)
8. Database admin account creation: username and password, minimum 15 character password enforced
9. Product admin account creation: always a local account (never OAuth), minimum 15 character password enforced
10. Product general user account creation: exactly one general user created during wizard, minimum 15 character password enforced, local account
11. Backup destination configuration: one destination configured during wizard; supported: Azure Blob, AWS S3, GCP Storage, local file export; additional destinations configured post-setup
12. Backup schedule configuration (default: weekly)
13. Backup retention configuration (default: four)
14. Compose file and update.sh generation (Docker only)
15. Deployment execution: cloud deployments provision Terraform state storage then run terraform init and apply; Docker deployments run docker compose up -d
16. Random daily update check time generation

---

## Authentication and Roles

### Built-in Local Admin
- Created during first-run wizard; always a local account, never OAuth
- Cannot be removed, disabled, demoted, or converted
- No collection of its own; emergency access guarantee
- These constraints are enforced by the application, not convention

### Admin Role
- Multiple admin accounts supported; local or OAuth (except built-in which is always local)
- No collection of their own; can view (never modify) all general user collections
- Account management: add users (admin or general), remove users (triggers export workflow, never built-in local admin), disable accounts (reversible, never built-in local admin), re-enable disabled accounts, block and unblock self-enrollment
- Can trigger database and schema updates (admin approval required for schema updates)
- Can manage: instance branding, TCGPlayer API key, backup destinations and schedule, OAuth configuration (post-setup), can view and delete removed user export files

### General User Role
- Local or OAuth; has their own collection (cards, sealed product, serialized cards, slabs) and wishlist
- Can modify only their own collection and wishlist; cannot see other users' data
- Cannot perform administrative actions; can see update status in About view

### Self-Enrollment
- Off by default on new instances
- When enabled: new users get immediate general user access, no approval step required
- Admin can enable or disable at any time post-setup

### OAuth Providers (configured post-setup): Google, Microsoft (Live and Entra ID), GitHub

### Account States
- Active
- Disabled (cannot log in, data retained, reversible, never applied to built-in local admin)
- Removed (permanent, triggers data export before deletion)

### Account Removal Export
- On removal: collection data exported to Product-specific backup format before deletion
- Export labeled with username and removal timestamp; stored in admin panel, available for download
- Live collection data deleted only after successful export
- Export failure blocks removal - data safety takes precedence
- Export files retained until admin explicitly deletes them - no automatic expiry
- Removal blocked if export fails - admin notified with clear recovery instructions

### Last Local Admin Protection
- System prevents removal, disabling, or demotion of the last remaining local admin account
- Built-in local admin is always protected regardless of how many other local admins exist

---

## Data Model

### Content Types Received via Update Packages
All canonical data arrives as fully resolved flat view. No layer logic exists in the Product.

| Content type | Notes |
|---|---|
| Cards | Fully resolved flat view; includes rarity, set_type, treatments array |
| Card images | Bundled in update packages |
| Card pricing | Per-set pricing.json in packages; may be refreshed per card via TCGPlayer |
| Sets | Fully resolved flat view; includes set_type |
| Treatments | Reference table, never hardcoded |
| Set symbols | Keyrune TTF font, bundled; updated with app version updates; never fetched at runtime |
| Sealed product | Fully resolved flat view; category_slug and sub_type_slug shipped directly |
| Sealed product images | Bundled in update packages |
| Oracle ruling URLs | Stored as card field, linked only |
| Slabs | Product-managed only, NOT in update packages; slabs content_version key always 0.0.0/0 in manifests |
| Serialized cards | Product-managed only, not in update packages |
| Grading agencies | Product-managed only, NOT in update packages; canonical agencies seeded at first run |

### Treatments Reference Table
Received via update packages, versioned independently. Never hardcoded in application code or UI. All treatment display logic references this table.

Current treatments (as of 2026-03-08): regular->Regular, foil->Foil, surge-foil->Surge Foil, fracture-foil->Fracture Foil, etched-foil->Etched Foil, textured-foil->Textured Foil, galaxy-foil->Galaxy Foil, serialized->Serialized, gilded-foil->Gilded Foil, artist-proof->Artist Proof, promo->Promo.

Storage: normalized lowercase with hyphens always. Display: as listed above. New treatments arrive via update packages without application code changes.

### Card Condition
Stored as enum (fixed, not a reference table): NM (Near Mint), LP (Lightly Played), MP (Moderately Played), HP (Heavily Played), DMG (Damaged).

Autographed is a separate boolean field (default false). When autographed is true, condition grade is preserved and displayed alongside. Display example: "NM - Autographed"

### Collection Entry Fields (Standard)
- Card identifier (required, `^[a-z0-9]{3,4}[0-9]{3,4}[a-z]?$`), Treatment (required, from treatments table), Quantity (required, integer), Condition (required, enum), Autographed (boolean, default false)
- Acquisition date (required, defaults to current date), Acquisition price (required, defaults to current market value at time of entry), Notes (optional)
- Both acquisition fields editable after entry

### Serialized Card Tracker Fields
Same as standard collection entry except: Serial number (required, integer), Print run total (required, integer); acquisition date and price are required with no defaults (must be entered at time of addition).

### Slab Tracker Fields
- Card identifier, Treatment, Grading agency (required, from grading agency table), Grade (required, string), Certificate number (required, string)
- Serial number (optional, integer - only if slabbed card is also serialized), Print run total (optional, integer - required if serial number present)
- Acquisition date and price required with no defaults; Notes (optional); both acquisition fields editable after entry

### Sealed Product Inventory Fields
- Product identifier (required), Quantity (required, integer), Condition (required, enum)
- Acquisition date (required, defaults to current date), Acquisition price (required, defaults to current market value), Notes (optional)
- Cannot be marked as opened; both acquisition fields editable after entry

### Grading Agency Reference Table
Canonical agencies are NOT received via update packages - they are seeded into the Product at first run and are fixed. Product instance admins can add local agencies.

Fields: agency code (required, unique across canonical and local, e.g. "PSA"), agency full name (required), validation URL template (required; configurable by admin for local agencies, not modifiable for canonical), supports direct certificate lookup (boolean, default true), source (canonical or local, system-assigned), active flag (boolean, default true).

Initial canonical agencies (URL templates use the `{cert}` placeholder; the frontend substitutes the certificate number):
- PSA (Professional Sports Authenticator) - `https://www.psacard.com/cert/{cert}` - supports-direct-lookup: true
- CGC (Certified Guaranty Company) - `https://www.cgccards.com/certlookup/{cert}` - supports-direct-lookup: true
- ISA (International Sports Authentication) - `https://www.isagrading.com/certificate-verification?certificateNumber={cert}` - supports-direct-lookup: true
- BGS (Beckett Grading Services) - `https://www.beckett.com/grading/card-lookup` - supports-direct-lookup: false (JS form, no documented deep-link)
- SGC (Sportscard Guaranty) - `https://www.gosgc.com/auth-code` - supports-direct-lookup: false (JS form, no documented deep-link)
- CCC (Certificateur de Cartes de Collection) - `https://cccgrading.com/en/ccc-card-verification` - supports-direct-lookup: false

Certificate validation: supports-direct-lookup true -> "Verify Certificate" link opens directly to record with cert number interpolated into URL template via the `{cert}` placeholder. supports-direct-lookup false -> link opens landing page, certificate number displayed prominently alongside link for manual entry.

Agency collision handling (identical codes): admin notified before update is applied; all records referencing local agency remapped to canonical version automatically; admin must acknowledge before update proceeds.

Local agency deletion with existing records: UI prompts admin to select replacement agency; all impacted records remapped; deletion cannot proceed without replacement if records exist; if no records reference the agency, deletion proceeds without prompt.

---

## Values and Metrics

### Universal Filters
Applied across all views where contextually appropriate. Filters that add no value in a given context are hidden (e.g. set filter suppressed when viewing a single set).

Set (`^[a-z0-9]{3,4}$`), Color (White/Blue/Black/Red/Green/Colorless/Multicolor), Condition (NM/LP/MP/HP/DMG), Card type (top-level MTG types only: Creature, Instant, Sorcery, Land, Enchantment, Artifact, Planeswalker, Battle, etc. - subtypes deferred, do not prevent architecturally), Treatment (from treatments table), Autographed (boolean), Serialized (boolean), Slabbed (boolean), Sealed product (boolean), Sealed product category (from taxonomy table; suppressed when table is empty), Sealed product sub-type (from taxonomy table; suppressed when empty or no category selected), Grading agency (where applicable).

### Collection Value
Calculation: current market value x quantity. Breakdown by content type: cards, sealed product, serialized cards, slabs. Viewable at: per card, per set, per content type, per collection. Universal filters applicable at all levels.

### Profit/Loss
Calculation: (current market value x quantity) - (acquisition price x quantity). Available at all same levels as collection value. Universal filters applicable.

### Historical Values
Two price points only: original acquisition price and current market value. No intermediate price history stored.

### Pricing Data
Current market value from update packages (authoritative). Direct TCGPlayer query updates stored value immediately (requires user or admin-supplied API key). TCGPlayer-sourced price always overwritten by next update package regardless of which is newer. No UI distinction between TCGPlayer-refreshed price and update package price. UI displays date of last overall card data update (not per-card).

### TCGPlayer Direct Query
Requires API key supplied by user or Product instance admin. Configured in Product settings post-setup. CountOrSell does not proxy this connection. Single card query only (set code plus card number). If no API key configured, feature is not available. Key stored securely, never in plain text.

### Set Completion Tracking
Displays raw count (e.g. 110 of 115) and percentage (e.g. 95.7%). Default: one copy of each card counts regardless of treatment. User setting toggle: count only non-foil/regular treatment variants. Per-user setting stored with user preferences.

### Total Card Count
Cards: total count with slices by all universal filters. Serialized cards: separate count, own slice view. Slabs: separate count, own slice view. Sealed product: separate count with total value.

### Collection Sorted by Value
Cards sortable by current market value across all sets. Universal filters applicable. Profit/loss column available alongside current value.

### Wishlist
Per user. Current market value displayed per card. Total wishlist value calculation. Universal filters applicable. Wishlist is a separate feature from the collection.

---

## Collection Overview Dashboard
- Default landing page after login for general users
- User can change default to any other tab or page; default page preference stored per user
- Surfaces all metrics with universal filtering
- Admins see read-only view of all user collections, no own collection view

---

## Update System

### Content Updates
- Check frequency: once daily at a random time generated during wizard
- Manual check trigger available to Product instance admins at any time
- Content-only updates applied automatically in background; no user interaction required
- Daily update check service checks www.countorsell.com/updates/manifest.json; applies content updates automatically; surfaces schema updates to admin for approval

### Schema Updates
- Require explicit Product instance admin approval before proceeding
- Pre-update backup is mandatory and automatic before any schema update; failure blocks schema update
- Admin notified if pre-update backup fails
- If schema update fails after successful backup: automatic restore from pre-update backup; admin notified with clear recovery instructions

### Schema Migration on Container Startup
1. Detect schema version mismatch
2. Take pre-update backup silently
3. If backup succeeds: run migrations
4. If backup fails: abort startup, notify admin, do not migrate
5. If migration fails: restore from backup automatically, abort startup, notify admin

### Update Check Manifest
Polls `www.countorsell.com/updates/manifest.json`. Update source is not configurable. Checksums verified per-file before applying. Two-level manifest: website manifest and per-package manifest.

Website manifest format:
```json
{
  "schema_version": "1.0.0",
  "generated_at": "<ISO 8601>",
  "minimum_product_version": "1.0.0",
  "content_versions": {
    "cards": { "version": "1.2.0" },
    "sets": { "version": "1.1.0" },
    "sealed_products": { "version": "1.0.0" },
    "treatments": { "version": "1.0.0" },
    "images": { "version": "1.1.0" },
    "taxonomy": { "version": "1.0.0" }
  },
  "packages": [
    {
      "package_id": "<id>",
      "package_type": "full|delta",
      "download_url": "<url>/package.zip",
      "manifest_url": "<url>/manifest.json",
      "base_full_version": "1.0.0 or null for full",
      "generated_at": "<ISO 8601>"
    }
  ]
}
```

Per-package manifest format:
```json
{
  "package_type": "full|delta",
  "generated_at": "<ISO 8601>",
  "base_full_version": "1.0.0 or null",
  "schema_version": "1.0.0",
  "content_versions": {
    "cards":           { "version": "...", "record_count": 123 },
    "sets":            { "version": "...", "record_count": 42 },
    "sealed_products": { "version": "...", "record_count": 18 },
    "treatments":      { "version": "...", "record_count": 11 },
    "taxonomy":        { "version": "...", "record_count": 5 },
    "prices":          { "version": "...", "record_count": null },
    "images":          { "version": "...", "record_count": null },
    "slabs":           { "version": "0.0.0", "record_count": 0 }
  },
  "retained_full_versions": ["1.0.0"],
  "checksums": {
    "metadata/treatments.json": "sha256:<hex_lowercase>",
    "metadata/sets/eoe/set.json": "sha256:<hex_lowercase>",
    "metadata/sets/eoe/cards.json": "sha256:<hex_lowercase>",
    "metadata/sets/eoe/pricing.json": "sha256:<hex_lowercase>",
    "metadata/sealed/<id>.json": "sha256:<hex_lowercase>",
    "images/sets/eoe/<card_id>.jpg": "sha256:<hex_lowercase>",
    "images/sealed/<id>.jpg": "sha256:<hex_lowercase>"
  }
}
```

ZIP file structure (package.zip). The ZIP carries metadata only - images are NOT in it:
```
manifest.json
manifest.json.sig
metadata/
  treatments.json          - array of {treatment_id, normalized_name, display_name, sort_order}
  taxonomy.json            - {version, categories:[{slug, display_name, sort_order, sub_types:[{slug, display_name, sort_order},...]}]}
  sets/{set_code}/
    set.json               - {set_code, name, card_count, released_at, set_type, scryfall_id}
    cards.json             - array of {card_id, set_code, collector_number, name, oracle_id,
                             mana_cost, cmc, type_line, oracle_text, colors, color_identity,
                             keywords, layout, rarity, scryfall_id, oracle_ruling_uri,
                             is_reserved, treatments, image_path}
                             Note: image_path is nullable; present only when the package
                             publishes an image blob for the card.
                             treatments is an array of normalized_name strings.
    pricing.json           - array of {card_id, treatment, price_usd, captured_at}
                             treatment is normalized_name; price_usd nullable; captured_at ISO 8601 UTC.
  sealed/{product_id}.json - {product_id, set_code, name, category_slug, sub_type_slug,
                             front_image_blob_name, supplemental_image_blob_name}
                             set_code, category_slug, sub_type_slug are all nullable.
```

Images are published as loose blobs alongside the ZIP, at the package base URL (the directory
holding manifest.json), NOT inside the ZIP:
```
{package_base_url}/images/
  sets/{set_code}/{card_id}.jpg
  sealed/{product_id}.jpg
  sealed/{product_id}_s.jpg
```
They are enumerated from the `images/` keys in the manifest `checksums` map and fetched one file
per request (up to 10 concurrent), each verified against its checksum. Image failures are
non-fatal and happen outside the apply transaction. A full package is currently ~2,850 metadata
files in the ZIP plus ~98,000 individual image fetches, so anything fronting the package origin
is sized by image count, not by ZIP size.

Package types: "full" (complete snapshot, base_full_version is null), "delta" (incremental from base_full_version, contains only changed files). Deltas are cumulative from their base_full_version; sequential application not required. Backend retains 3 full versions at all times. No separate schema packages - schema version is a metadata field only; schema migrations run on startup. slabs content type is always present in manifests with version 0.0.0 and record_count 0 (placeholder only - no slab data is ever shipped).

### Application Version Updates
Docker: UI notifies admin when new version is available; update performed via generated update.sh script (wraps docker compose pull and docker compose up -d); UI displays exact script location and commands; no Docker socket access from within containers.

Cloud (Azure, AWS, GCP): UI-triggered update through deployment infrastructure; native update mechanism per cloud provider.

Both: identical schema migration and pre-update backup behavior; admin notified of pending updates in-app (default); email notification optional, configurable in settings.

Update notifications: admin gets in-app notification (default) and optional email. General users see current version, latest released version, and update pending status in About view only.

---

## Backup and Restore

### Backup Scope
Includes: user accounts and preferences, collections (cards, sealed product, serialized cards, slabs), wishlist data, application configuration (branding, settings, OAuth configuration), removed user export files, database schema version.

Excludes: canonical data (cards, sets, treatments, sealed product reference data, images) - re-downloaded from update packages after restore.

### Backup Types
Two distinct types, separately identified and tracked, stored in the same destination:
- Scheduled backups: labeled with instance name, timestamp, type. Default retention: four most recent, configurable.
- Pre-update backups: labeled with instance name, timestamp, schema version, type. Default retention: four most recent, configurable, independently of scheduled backups. Triggered automatically before any schema update; failure blocks schema update from proceeding.

### Backup Schedule and Destinations
- Default: weekly; configurable by admin; both scheduled and manual triggers supported
- One destination configured during wizard; additional destinations configurable post-setup; all configured destinations receive every backup
- Supported: Azure Blob Storage, AWS S3, GCP Storage, local file export (always available)

### Restore Scenarios
All restore scenarios (same instance recovery, new instance migration, first-run wizard restoration) use identical restore logic. After restore, canonical data update required if instance is behind current versions.

Partial restore: not implemented in initial release; do not prevent architecturally.

Restore validation: block with clear error if backup schema version is newer than current deployment; provide clear instructions to update deployment first.

---

## About View
Available to all users. Displays: current application version, latest released application version, whether an update is pending, date of last content update, instance name, demo environment notice (isDemo, demoSets) when in demo mode. Does not display update package contents or any administrative controls.

---

## Demo Mode

Demo mode is a runtime-only configuration state. Not a user setting, not a database flag, not configurable by any user or admin through the UI.

**Activation:** Set `DEMO_MODE=true`. Detected at startup and never changes at runtime.

**Demo sets (fixed, stored lowercase):** lea, 2ed, vis, eoe, fdn, ecl, tla, fin, dsk, usg, ulg, uns, p23, tdm

**Environment variables:**
```
DEMO_MODE=true           # Activates demo mode
DEMO_EXPIRES_AT=         # ISO 8601 datetime for countdown clock (optional)
```

**Behavior:**
- Instance name overridden to "CountOrSell Demo" in all API responses (INSTANCE_NAME env var ignored)
- Persistent non-dismissible banner shown to all users; countdown clock shown when DEMO_EXPIRES_AT is set
- Filter scope indicator on all collection views noting results are limited to demo sets
- About view includes a demo environment section
- `GET /api/demo/status` returns 200 with demo state (isDemo, expiresAt, secondsRemaining, visitorId, demoSets); returns 404 when not in demo mode
- Visitor tracking uses per-session UUID stored in ASP.NET Core session (key: "visitor_id")

**Locked endpoints (return 403, message: "This action is not available in demo mode."):**
- `POST /api/collection/refresh-price/{cardIdentifier}`, `GET /api/wishlist/export/tcgplayer`
- `POST /api/wishlist/import`, `POST /api/serialized/import`, `POST /api/slabs/import`, `POST /api/sealed-inventory/import`
- `POST /api/backup/trigger`, `POST /api/restore`, `POST /api/restore/{backupId}`
- `POST /api/backup/destinations`, `DELETE /api/backup/destinations/{id}`
- `PATCH /api/settings/instance`, `PATCH /api/settings/self-enrollment`
- `PATCH /api/settings/oauth/{provider}`, `DELETE /api/settings/oauth/{provider}`
- `POST /api/updates/check`, `POST /api/updates/schema/{id}/approve`
- `POST /api/users/{id}/remove`

**Allowed in demo mode:** All read operations unrestricted. Users can add, modify, and remove their own collection and wishlist entries (affecting shared demo data) - intentionally permitted for full product exploration.

**Seed script:** `docker/scripts/demo-seed.sql` populates a freshly migrated database with demo accounts and sample data. Usage: `psql "$POSTGRES_CONNECTION" -f docker/scripts/demo-seed.sql`. SQL file includes placeholder bcrypt hashes that must be replaced with real hashes before use.

**Frontend:** DemoProvider wraps the app at root level. `useDemo()` returns `{ isDemo, demoSets, secondsRemaining }`. DemoBanner: persistent notice. DemoLock: wrapper that disables child elements (semi-transparent, pointer events disabled, tooltip explains restriction). FilterScopeIndicator: note near filter panel listing demo sets.

---

## Environment Variables
All sensitive configuration stored securely. Never hardcode credentials or connection strings.
```
# Database connection is resolved once at startup in this priority order:
#   1. ConnectionStrings:Default (appsettings)
#   2. POSTGRES_CONNECTION (full Npgsql connection string)
#   3. Individual DB_* vars below (assembled into a connection string)
# The resolved string is written back into IConfiguration so downstream
# services (BackupService, RestoreService) read it via GetConnectionString.
POSTGRES_CONNECTION=          # Full PostgreSQL connection string (optional if DB_* set)
DB_HOST=                      # PostgreSQL host (default: localhost)
DB_PORT=                      # PostgreSQL port (default: 5432)
DB_NAME=                      # Database name (default: countorsell)
DB_USER=                      # PostgreSQL username (required unless POSTGRES_CONNECTION set)
DB_PASSWORD=                  # PostgreSQL password (required unless POSTGRES_CONNECTION set)
PORT=                         # HTTP port Kestrel listens on (default: 3000). ASPNETCORE_URLS
                              # overrides it if explicitly set; the base image's
                              # ASPNETCORE_HTTP_PORTS is cleared so it cannot conflict.
SETUP_TOKEN=                  # First-run setup token. Auto-generated at startup (192-bit
                              # CSPRNG) and printed to container logs if unset; used once by
                              # the browser first-run flow (/setup) before any user exists.
UPDATE_CHECK_TIME=            # HH:MM format, random time generated by wizard
INSTANCE_NAME=                # Branding text
PUBLIC_BASE_URL=              # Canonical public origin (e.g. https://app.example.com).
                              # Pins the URL used in outbound user-facing links (invite
                              # emails, etc). When unset, falls back to the incoming
                              # Host header - host-header injection is possible until set.
BACKUP_SCHEDULE=              # Cron expression for backup
BACKUP_RETENTION=             # Number of backups to retain
BLOB_BACKUP_CONNECTION=       # Primary backup destination
OAUTH_GOOGLE_CLIENT_ID=       # Retrieved from secure store
OAUTH_GOOGLE_CLIENT_SECRET=
OAUTH_MICROSOFT_CLIENT_ID=
OAUTH_MICROSOFT_CLIENT_SECRET=
OAUTH_MICROSOFTENTRA_CLIENT_ID=
OAUTH_MICROSOFTENTRA_CLIENT_SECRET=
OAUTH_MICROSOFTENTRA_TENANT_ID=    # Tenant GUID, "common", "organizations", or "consumers"
OAUTH_GITHUB_CLIENT_ID=
OAUTH_GITHUB_CLIENT_SECRET=
TCGPLAYER_API_KEY=            # Optional, user/admin supplied
DEMO_MODE=                    # "true" to activate demo mode
DEMO_EXPIRES_AT=              # Optional ISO 8601 expiry for demo countdown clock
CLOUD_PROVIDER=               # Set by Terraform: "azure", "aws", "gcp", or absent for Docker
AZURE_SUBSCRIPTION_ID=        # Azure only - set by Terraform
AZURE_RESOURCE_GROUP=
AZURE_APP_NAME=
CLOUD_APP_RUNNER_SERVICE_NAME=# AWS only - set by Terraform
CLOUD_REGION=
CLOUD_ECR_REGISTRY=           # {account_id}.dkr.ecr.{region}.amazonaws.com
GCP_PROJECT_ID=               # GCP only - set by Terraform
GCP_REGION=
GCP_SERVICE_NAME=
```

---

## File Structure
```
/src
  /Api                  # API controllers
  /Background           # Background services (Updates, Backup, AppVersion)
  /Data                 # Repository layer (Canonical, Collection, Slabs, Serialized,
                        #   SealedInventory, Wishlist, Users, GradingAgencies)
  /Domain               # Business logic (Updates, Collection, Metrics, Backup, Auth)
  /Infrastructure       # External service clients
  /Client               # React frontend (Dashboard, Collection, Serialized, Slabs,
                        #   SealedProduct, Wishlist, Metrics, Admin, About, Setup)
/docker
  /compose              # Generated Compose files
  /scripts              # update.sh and helpers
/infrastructure         # Terraform configuration
  /azure, /aws, /gcp    # Each: main.tf, variables.tf, outputs.tf, /modules/
```

---

## Deployment

### Docker Image
- Registry: ghcr.io/darkgrotto/countorsell
- Tags: `:latest` (most recent stable), `:X.Y.Z` (specific version), `:X.Y` (latest patch for minor), `:X` (latest minor for major), `:dev` (built from every push to main, unstable, not for production)
- Architectures: linux/amd64, linux/arm64
- Version tags created manually by pushing a git tag in format vX.Y.Z (e.g. v1.2.3). Bump `<Version>` in `CountOrSell.Api.csproj` in a commit first - `ProductVersion.Current` reads it via `AssemblyInformationalVersion`, so tagging without it ships an image whose app reports the previous version and immediately believes itself out of date. Pushing the tag runs `release-image.yml`, which builds linux/amd64 + linux/arm64, pushes `X.Y.Z`/`X.Y`/`X`/`latest`, and then creates the GitHub Release. The Release is not optional: `AppVersionService` reads `releases/latest` from the GitHub API, so a tag without one publishes images that no instance is ever told about. The trigger pattern is `v[0-9]+.[0-9]+.[0-9]+` - a pre-release suffix such as `v1.2.0-rc1` matches nothing and silently builds nothing.
- **Claude Code must never create git tags**

### Build Commands
```bash
# Local multi-arch build (requires Docker Desktop with Buildx and QEMU):
docker buildx build --platform linux/amd64,linux/arm64 \
  -t ghcr.io/darkgrotto/countorsell:dev --push .

# Health check test:
docker compose -f docker/test/docker-compose.test.yml up --abort-on-container-exit
```

---

## Open Decisions

Each entry lists the current state (what exists in the codebase today) and the concrete next step to close it. Items closed since project start are recorded in the Decision Log below.

- [ ] **Partial restore** (deferred, do not prevent architecturally)
  - State: full-restore works end-to-end. No selection UI; no apply-subset backend path.
  - Next: design the selection UI (which content types / users / date ranges), then a backend `RestoreService.RestoreSubsetAsync` that operates inside a single transaction.

- [ ] **Email notification service for admin update alerts**
  - State: `EmailNotificationService.SendUpdateNotificationAsync` is a stub - it logs but never sends. In-app notifications already work via `AdminNotificationService`. (`SendInvitationAsync` was hardened 2026-08-02 to stop logging the recipient address and invite-token URL.)
  - Next: pick a provider strategy (SMTP direct, or an abstraction over SES / SendGrid / Mailgun / Postmark) and add the provider-config keys to `docs/configuration.md`. Wire SMTP creds through `IConfiguration` like the OAuth providers do.

- [ ] **Cloud deployment registry is hardcoded to GHCR**
  - State: `AzureDeploymentService` (and the AWS/GCP equivalents) hardcode `ghcr.io/darkgrotto/countorsell:{tag}` when changing the image tag on an in-app update. Fine while every deployment pulls from GHCR (the single-public-registry model), but a private-registry deployment (e.g. Azure ACR with `AcrPull`) would be silently repointed to GHCR.
  - Next: make the registry/image reference configurable (env var, default GHCR) and, for private registries, grant the managed identity the corresponding pull role in Terraform. Do not switch the default off GHCR - it stays the canonical cross-provider registry.

- [ ] **Mobile: Collection table card-reflow** (deferred, do not prevent architecturally)
  - State: the collection-family tables (Serialized, Wishlist, Slabs, Sealed Product, Reserved List) reflow to labeled cards below `sm` via the `.card-table` CSS + `data-label` cells. `Collection.tsx` (1500+ lines) stays on polished horizontal scroll (`max-sm:min-w-max`) rather than risk a large reflow rewrite.
  - Next: apply the `.card-table` + `data-label` pattern to the Collection table, or extract a shared data-table component the collection pages render through.

- [ ] **Mobile: top-nav layout drawer** (deferred)
  - State: the sidebar nav layout has a mobile hamburger drawer (`MobileNav` + `Sheet`). The opt-in top-nav layout (`navLayout: 'top'`) degrades to a horizontally scrolling nav bar on phones, which is tolerable but not a first-class mobile pattern.
  - Next: give the top-nav layout the same hamburger/off-canvas treatment as the sidebar layout so both layouts are equivalent on mobile.

## Decision Log
Non-obvious facts not fully captured in body sections above.

- 2026-03-18 - Taxonomy slugs are PKs (no integer IDs). On taxonomy replacement in an update, orphaned sealed product inventory references are nulled.
- 2026-04-14 - CMC column uses unbounded numeric precision to handle extreme values (e.g. Gleemax CMC 1000000).
- 2026-05-18 - Grading agency URL templates use the `{cert}` placeholder (the frontend substitutes via `.replace('{cert}', ...)`). Previous seeds used `{0}` which silently no-op'd and produced broken Verify-Certificate links.
- 2026-05-18 - PSA, CGC, ISA expose documented direct cert-lookup URLs; BGS, SGC, CCC use JS-rendered forms on landing pages with no documented deep-link pattern and are seeded with `supports-direct-lookup=false`.
- 2026-05-18 - Application version check reads the latest GitHub release at `https://api.github.com/repos/darkgrotto/COS_Product/releases/latest` and strips the leading `v` from `tag_name`. Aligns with the manual `vX.Y.Z` tag flow in Deployment; rate limit (60/hr unauthenticated per IP) is well above once-daily polling.
- 2026-05-18 - Card subtypes are stored as a comma-joined denormalized column (`cards.card_subtypes`) parsed from `type_line` at ingestion time. Filter is `filter.cardSubtype` (substring `Contains` match, same precision profile as `filter.cardType`). Backfill migration handles single-face cards precisely; multi-face cards self-correct on next content update.
- 2026-05-19 - All three cloud backup destinations (`azure-blob`, `aws-s3`, `gcp-storage`) are now functional and exercised by Testcontainers integration tests (Azurite / LocalStack / fake-gcs-server). Config schema per destination is documented in `docs/configuration.md`; missing required fields throw labeled `ArgumentException` from `BackupDestinationFactory`. Auth model: Azure uses connection-string, AWS falls back to the SDK default credential chain when no static keys supplied, GCP falls back to Application Default Credentials.
- 2026-05-19 - Per-treatment pricing is now surfaced everywhere market value is shown. Effective market value resolves as: per-treatment row in `card_prices` keyed by `(cardIdentifier, treatmentKey)` first; `card.currentMarketValue` (regular-treatment price) as fallback. Applied in `MetricsService` (collection / serialized / slab aggregates, set-completion value, top-cards ranking), `WishlistController.GetAll`, `SerializedController.GetAll`, and `SlabsController.GetAll`. `CollectionController` already had this pattern. If a `card_prices` row exists but `PriceUsd` is null, the entry contributes 0 to sums - matches "TCG knows about this treatment but has no price" semantics rather than silently substituting the regular price.
- 2026-08-02 - Docker containerization landed on main (multi-stage Dockerfile, non-root user, PORT-driven Kestrel, root `docker-compose.prod.yml` for app + postgres + backup). DB connection resolution unified: `ConnectionStrings:Default` -> `POSTGRES_CONNECTION` -> individual `DB_HOST/DB_PORT/DB_NAME/DB_USER/DB_PASSWORD`, resolved once in `Program.cs` and written back into config. `.env` loaded via `dotenv.net`.
- 2026-08-02 - Browser-based first-run setup added for direct container deploys (no wizard). `SetupController` exposes `GET /api/setup/status` and `POST /api/setup/initialize`; `SETUP_TOKEN` is auto-generated at startup (192-bit CSPRNG) and logged to stdout when no users exist. `SetupGuard` redirects to `/setup` until the first user exists. Token compared with `CryptographicOperations.FixedTimeEquals`; `initialize` hard-blocks once any user exists.
- 2026-08-02 - Cookie `SecurePolicy` changed `Always` -> `SameAsRequest` (antiforgery + auth cookies) so they work behind an SSL-terminating proxy and over plain HTTP. Behind the intended TLS proxy (`X-Forwarded-Proto=https` via ForwardedHeaders) the cookies still carry `Secure`.
- 2026-08-02 - Watchtower auto-updater and its `/var/run/docker.sock` mount were removed from `docker-compose.prod.yml` (root-equivalent host exposure; violated the "no Docker socket access" rule). App version updates stay operator-driven: `docker/scripts/update.sh` (`docker compose pull && up -d`) on Docker, and the admin-only `POST /api/updates/deploy` -> `ICloudDeploymentService` (managed identity restart) on cloud.
- 2026-08-02 - Dependabot + CodeQL activated. Resolved: SixLabors.ImageSharp 3.1.11, postcss 8.5.25, @babel/core 7.29.7, react-router-dom 7.14.0 -> 7.18.2 (clears 8/9 react-router advisories; #17 RSC-mode CSRF needs a v8 major and is N/A to this client-only `BrowserRouter` SPA - dismissed). `pr.yml` `GITHUB_TOKEN` pinned to `contents: read`. `EmailNotificationService.SendInvitationAsync` no longer logs the recipient email (PII) or invite-token URL (secret). 11 `cs/log-forging` alerts dismissed (validated/trusted/authenticated-admin inputs via structured logging).
- 2026-08-03 - Vite 5 -> 8 and @vitejs/plugin-react 4 -> 6 (clears the dev-server-only vite/esbuild advisories). `vite.config.ts` uses `import.meta.dirname` (Vite 8 native loader dropped `__dirname`); Dockerfile frontend stage `node:20-alpine` -> `node:22-alpine` (Vite 8 needs Node ^20.19 || >=22.12). Build now runs on Rolldown.
- 2026-08-03 - OAuth sign-in implemented end-to-end (closes the pre-existing bypass where a configured provider signed the external principal straight into the main auth cookie). Design: dedicated `External` cookie scheme (SameSite=Lax, 10 min, grants no `[Authorize]` access) is every OAuth/OIDC handler's `SignInScheme`; `OAuthProviders` maps lowercase route ids to registered scheme names (`google`->`Google` etc. - never pass the route value to `Challenge()`); callback matches `(provider, providerUserId)` via `GetByOAuthAsync`. Unknown identities are ALWAYS rejected (no auto-provisioning, regardless of self-enrollment) with a deduped admin notification (`NotifyOnceAsync`, category `auth`); access is granted by the user linking a provider from their profile (`GET /api/auth/oauth/{provider}/link`, link-user id rides in the DataProtection-signed OAuth state and is re-checked against the live session at callback). No email-based auto-linking. Unlink blocked when the account has no password. Flat `OAUTH_*` env vars now alias the `OAuth:*` config keys in Program.cs. Provider consoles must register `/signin-<provider>` (middleware path) as the redirect URI, not the `/api` callback route. Credentials saved via the admin UI apply WITHOUT restart: all four handlers are registered unconditionally with option lambdas that read `IConfiguration` at options-build time (placeholder creds satisfy validation when unconfigured; challenges gate on `IsConfigured`, stray `/signin-*` hits fall into an `OnRemoteFailure` redirect); `DbAppSettingsReloader` (attached to the DB config source) re-reads `app_settings` and raises the config reload token after settings saves, and per-scheme `ConfigurationChangeTokenSource` registrations rebuild the handler options. Also covers the TCGPlayer key (read from config per call). Env-var credential changes still require restart (process env is read at startup).
- 2026-09-08 - "Update available" is a version comparison, not string inequality. `AboutController` and `UpdatesController` both tested `latest != ProductVersion.Current`, so an instance reported an update whenever the two differed - including when it was ahead. Seen live: an instance on 1.2.1 whose cached latest was still 1.2.0 (the GitHub release check had been rate limited, so the last known value stood) advertised an update to an older release. String comparison also misorders digit widths - "1.10.0" sorts below "1.9.0" as text. `AppVersionComparison.IsUpdateAvailable` parses both sides, tolerates a leading `v` and build metadata, and reports nothing when either side is unparseable rather than guessing; the About view shows both strings regardless. Note the release check is unauthenticated and shares GitHub's 60/hr per-IP limit, so a NAT'd or busy network can exhaust it and leave the cached value stale for a while - that part is expected, and keeping the last known value is the intended failure mode.
- 2026-09-07 - `Step15_Deploy` (then `Step16_Deploy`) pulls before `up -d`. Compose's default pull policy is `missing`, so an image already cached locally is reused however old it is - a first-run wizard silently deployed a `:dev` pulled hours earlier, and the only symptom was the running app reporting an older version than the tag implied (1.1.0 from an image built before the 1.2.0 bump). A failed pull warns rather than aborting, since a cached image is still deployable offline and `up` fails clearly on its own when the image is genuinely absent. `update.sh` already pulled; only the wizard's own deploy did not.
- 2026-09-07 - The wizard's initial-content-update prompt was removed, taking the sequence from 17 steps to 16. It set `config.DownloadInitialUpdate`, which nothing ever read - answering "no" had no effect, and nothing downloads content at startup either way (the update service sleeps until its scheduled time before its first run). A prompt implying a choice it does not have is worse than not asking. Content arrives on the daily schedule or on demand from Admin -> Operations -> Updates. Steps 15-17 renumbered to 14-16 and the classes renamed to match, so a file called `Step15_*` cannot print "Step 14".
- 2026-09-07 - Docker deployments are project-scoped so several instances can run on one host. Everything globally unique now derives from `COS_PROJECT_NAME` (Compose project, the three `container_name` values), and the volumes dropped their pinned `name:` so Compose prefixes the project. A pinned volume name ignores the project prefix, so every deployment on a host silently attached to the same database - a "fresh" install came up holding five-month-old data, and because first-run setup hard-blocks once users exist, the wizard then skipped account creation. `COS_PROJECT_NAME` defaults to `countorsell` and the volume keys lost their `countorsell_` prefix, so the default project reproduces `countorsell_postgres_data` / `countorsell_app_data` byte-identically - existing deployments keep their data with no migration. The wizard derives the project name by slugifying the instance name. `DB_HOST` is now the `postgres` service name rather than a container name, since Compose resolves service names on the project network however containers are named. Container names change `cos-*` -> `countorsell-*`; `reset-password.sh` and `restore.sh` default accordingly and still honour `POSTGRES_CONTAINER`. Verified by running two instances side by side: separate containers, separate volumes, both healthy, and a row written to one invisible to the other.
- 2026-09-07 - `docker/compose/nginx.conf` proxied to `http://app:8080` while the app listens on 3000, so every request through the reverse proxy returned 502 and the wizard's post-deploy health poll timed out after five minutes on a fresh install. 8080 was the base image's `ASPNETCORE_HTTP_PORTS`, which the Dockerfile clears (2026-08-02 containerization entry) - `nginx.conf` is a static file untouched since the initial commit and silently drifted when the app moved to `PORT ?? 3000`. The app service now pins `PORT=3000` explicitly rather than inheriting: `PORT` in `.env` is the published HTTPS port, a different thing sharing the name, and letting it reach the app would leave nginx proxying to the wrong port again. A test parses the app port out of generator output and the upstream out of `nginx.conf` and asserts they match, since nothing previously connected the two files. Note `DB_HOST` is pinned to the postgres `container_name`, not the service name, so renaming that container breaks the app's database connection.
- 2026-09-07 - `:latest` was published amd64-only. `docker-build.yml` ran on every push to main, pushed `:latest`, and carried no `platforms:`, so `docker/build-push-action` defaulted to the runner's single architecture - `docker compose up` on an arm64 host failed with "no matching manifest for linux/arm64/v8". It was also redundant and racing: `dev-image.yml` already covers push-to-main with a multi-arch `:dev`, and `release-image.yml` already publishes `X.Y.Z`/`X.Y`/`X`/`latest` multi-arch on version tags, so both workflows pushed the same tag on a tag push. Deleted `docker-build.yml`; that also restores the documented meaning of `:latest` (most recent stable, from a version tag) rather than whatever main last built. Note `:latest` stays amd64-only in GHCR until the next `vX.Y.Z` tag is pushed - `:dev` is multi-arch in the meantime. Also: the Compose app image is one `APP_IMAGE` variable holding the full reference, not `${REGISTRY}/countorsell` - the Step 3 prompt collects the full repository path (`ghcr.io/darkgrotto/countorsell`), so splitting it doubled the name. `Step16_Deploy` passes `--env-file` for the same reason `update.sh` does. Generator output is now covered by tests, including a byte-comparison against the tracked Compose file so the two cannot diverge again, and a bash 3.2 syntax check of the generated `update.sh`.
- 2026-09-07 - The wizard's generated Compose file is variable references only, never values. `DockerComposeGenerator` previously interpolated the database password, `SETUP_TOKEN` and the backup connection string directly into `docker/compose/docker-compose.yml`, which is tracked in git and not covered by `.gitignore` - regenerating and committing would have published credentials. Secrets now live solely in the deployment-root `.env` (gitignored, written 0600), and the tracked Compose file is byte-identical to generator output so the two cannot drift again. `.env` values escape `$` as `$$`: Compose interpolates inside `.env`, so an unescaped `p$ssw0rd-with-dollar` reaches the container as `p-with-dollar` - silently, and identically for both Postgres and the app, so the deployment starts fine with a password the operator never chose. `REGISTRY` and `PORT` carry defaults (`ghcr.io/darkgrotto`, `443`) because an empty value produces `/countorsell:latest` and `:443`, which Docker rejects outright. `update.sh` passes `--env-file` pointing two levels up, since Compose resolves `.env` from the Compose file's own directory, not the deployment root; it is applied through a shell function rather than an args array because an empty array under `set -u` is an unbound variable on bash 3.2, which macOS still ships.
- 2026-09-07 - Canonical deletion reconciliation. The package format has no tombstone, so absence from a FULL package is the only deletion signal: `ContentUpdateApplicator.ReconcileDeletionsAsync` runs on `package_type == "full"` only and never on a delta (a delta carries only what changed, so reading absence as deletion there would wipe the catalog). A full carrying no card/set/sealed data skips that content type rather than reading as "everything was deleted". Policy for records a user still holds: `cards`, `sets` and `sealed_products` gain a nullable `retired_at`. A record absent from a full is hard-deleted when nothing references it and retired when a collection/serialized/slab/wishlist entry does - retired records leave catalog surfaces (search, browse, set completion, reserved, random) but stay resolvable, so the user's entry keeps its name, set and treatment instead of degrading to a bare identifier, and `retiredFromCatalog` surfaces on collection responses as a "Not in catalog" badge. User data is never deleted by an update: there is no FK from `collection_entries` to `cards`, so nothing cascades. A record reappearing in a later full has `retired_at` cleared. Also: `PackageTypeLabel` maps the unchanged wire values to operator wording ("delta" -> Incremental Update, "full" -> Full Update) in update results and the admin redownload UI; branching still uses the literals. `PackageVersion.For` reads the manifest's authoritative top-level `version` (added to both the discovery index and per-package manifests, tracking the cards lineage). Already-published packages are never rewritten, so `PackageVersion.Resolve` is retained as the documented fallback for manifests signed before that field existed - it reconstructs the version as the value the most content types agree on, which sidesteps `slabs` (pinned 0.0.0, Product-owned) and the old in-`content_versions` `keyrune`. Delete Resolve only once pre-`version` packages have aged out of retention. `keyrune` now lives in a top-level `bundled_assets` object and never participates in the package version; `PackageVersion.BundledAssetVersion` reads it there and falls back to `content_versions` for older packages. Applied package version and bundled asset versions are persisted (`content_package_version`, `bundled_asset_versions`) and exposed on `GET /api/updates/status`. Result reads "Content updated: Incremental Update from Sept 7 (version 1.5.1)." Audited and found already correct: the apply path never treats a delta as metadata-only (no `PackageType` branching in the applicator - images, sealed, taxonomy and treatments all apply for whatever the package carries), and updates apply a single most-recent package rather than chaining deltas.
- 2026-09-07 - Card/treatment pairing is now enforced server-side. `CardTreatmentRule.Accepts` (Domain) is the single rule: a treatment must appear in `cards.valid_treatments`, but a card with no recorded treatments is unconstrained, so pre-existing entries and legacy imports are never blocked by absent data. Applied in `CollectionController` at create, update, bulk-set-treatment and both bulk-add-set endpoints. Update grandfathers an unchanged treatment so a legacy entry stays editable for quantity/condition/price. Bulk-set-treatment refuses and names the offending cards rather than partially applying, because the user selected those entries deliberately; bulk-add-set skips cards not printed in the treatment and reports them as `notPrinted` (folded into `skipped`), since adding a whole set in a premium treatment only ever applies to some printings. Frontend test runner added (vitest + testing-library + jsdom, `npm test`, wired into the `frontend` CI job); `availableTreatmentsFor` extracted from the third copy of the picker's option-derivation so it is shared and directly testable. Note `npm install` for the client must run under Node 24 - engine-strict blocks anything else - so use the frontend Docker stage or a node:24 container.
- 2026-09-07 - Treatment handling audited after the Backend's Scryfall sync began deriving treatments from `promo_types` as well as `finishes` (reference table 15 rows; six premium treatments carrying cards for the first time, four brand new). Ingestion and the API were already package-driven - `treatments.json` upserts new rows and per-card `treatments` become `cards.valid_treatments` - and the add-to-collection picker already enumerated from the card's associations. Three hardcodings removed in the UI: `sortTreatments` ordered by literal `regular`/`foil` keys instead of the reference table's `sort_order` (it was also duplicated in `Collection.tsx`); `Metrics.tsx` derived treatment labels by title-casing the key rather than reading `display_name`; several defaults resolved a literal `'regular'` rather than the first treatment by `sort_order`. Fixed a real data bug this exposed: selecting a card in the collection dialog refreshed the picker's options but left `form.treatment` pointing at a treatment the card may not have, so a foil-only serialized printing could be saved as Regular. All display paths already fall back to the raw key for an unknown treatment. Flagged, not fixed: `CollectionController` validates only that a treatment exists in the reference table, not that the card has it (import shares the gap), and the third-party CSV adapters in `CollectionImportExportService` flatten every premium treatment to a foil boolean because those external formats are genuinely closed-set - the native `cos` format round-trips the key verbatim.
- 2026-09-07 - An update that stores only some of a package's images no longer reports plain success. `ApplyContentUpdateAsync` / `ApplyImagesOnlyAsync` / `ApplyScopedImagesOnlyAsync` return `ImageSyncOutcome`; `UpdateCheckService` raises an admin notification and names the shortfall in the result when `Missing > 0`. Images stay best-effort and non-fatal - the metadata is worth applying without artwork - but a full package lists ~101,000 images, so a partial run previously left a visibly broken collection with no indication why. HTTP 429 is counted separately from other failures because it means the request budget in front of the package origin ran out (an operator fix), not a bad package. Decided against bundling images into the package ZIP to cut that request count: at ~110 KB each, 101,288 images is a ~10.9 GB archive, and `PackageDownloader` buffers the whole package in memory for checksum verification. Deltas carry no images at all, so bundling would not help routine updates either. Per-set image archives remain the option if the request count ever needs to come down.
- 2026-09-07 - Package host migration complete. The website manifest now emits `packages.countorsell.com` for every `download_url` / `manifest_url` (Backend commit 8f0cf58: a new `publish_public_base_url` Terraform variable feeds the `BlobStorage--PublishBaseUrl` Key Vault secret, replacing the storage module's `blob_service_url` output; no Backend C# change - `WebsiteManifestPushClient` already interpolated that one key). `UpdateSource` no longer allowlists the storage account host, so no storage account name is pinned in Product source and the account can move without a Product release. Verified before removal: all 16 URLs across 8 manifest entries on the stable host and none on the storage host, with the package manifest and its `.sig` byte-identical through it (signature verification is over the manifest bytes, so a transforming proxy would break updates). The Backend's pre-flight reachability check was split onto a separate internal base URL pointing at the storage origin, so publishing does not depend on the public path it verifies.
- 2026-09-07 - Dockerfile frontend stage `node:22-alpine` -> `node:24-alpine`. Node 22 is past active LTS; 24 is the current active LTS and satisfies Vite 8's `^20.19 || >=22.12`. Node 24 is enforced outside the Docker build too: `.nvmrc` (repo root) declares it for version managers, `engines: node ^24` in the client `package.json` declares the requirement, and `.npmrc` with `engine-strict=true` turns that from an npm warning into a hard install failure. The `.npmrc` is copied into the frontend stage before `npm ci`, so the container's Node is checked the same way. A `frontend` job in `pr.yml` builds the client outside Docker on the `.nvmrc` version, which is what keeps the three declarations honest - nothing else compares them. Enforcement exists because building on a different Node major rewrites most bundle content hashes: 18 of 35 moved between 22 and 24. Rebuild the tracked `wwwroot` on Node 24 only - easiest via the frontend stage (`docker build --target frontend`, then copy `/wwwroot` out) rather than a local toolchain. The image no longer receives the committed bundles at all (`src/CountOrSell.Api/wwwroot/` is in `.dockerignore`): the backend stage used to copy them in via `COPY src/` and then merge the fresh build over the top, which shipped one orphaned unreferenced chunk per bundle whose content hash had moved - 18 of 35 at the time of the Node bump.
- 2026-09-06 - Content updates were failing on every deployment (issue #14): the website manifest points `download_url` / `manifest_url` at the Backend's package storage origin, but `UpdateSource` allowlisted only `www.countorsell.com`, so every package manifest URL was rejected before it was fetched ("Found a package but could not fetch its manifest or signature"). The allowlist now covers the package storage origin as well. The reported apex-vs-www problem was already fixed in code - only `docs/updates.md` still documented the apex URL - but apex URLs appearing in a manifest are now rewritten to the `www` host rather than rejected, since the apex answers Cloudflare 1016. `UpdateSource.TryResolve` replaces `IsAllowed` so callers fetch the resolved URL, and the package base URL for image fetches is carried on `SignedPackageManifest.BaseUrl` (derived from the URL actually fetched) instead of being re-derived from the untrusted manifest field.
- 2026-09-06 - `packages.countorsell.com` allowlisted as the stable package host alongside the storage account, so a future Backend storage move needs no Product release. Not yet in DNS; both hosts are allowed until the website manifest emits the stable one. Package hosts are never rewritten to one another - only apex to `www` - because a CNAME target can require its own `Host` header (Azure Blob resolves the storage account from it).
- 2026-08-03 - Mobile responsive pass. Sidebar rail is `hidden md:flex`; `SidebarContent` shared by the desktop rail and a mobile drawer (`MobileNav` + new `Sheet` primitive on the existing Radix Dialog dep). Data tables: `max-sm:min-w-max` scroll polish everywhere, plus `.card-table` (CSS, `src/index.css`) reflow to labeled cards below `sm` on Serialized/Wishlist/Slabs/Sealed/Reserved (cells opt in via `data-label`). Add/edit dialog grids `grid-cols-2` -> `grid-cols-1 sm:grid-cols-2`. `wwwroot` build artifacts are tracked in git and must be rebuilt when frontend deps/config/source change.
- 2026-12-25 - Avatar processing moved from SixLabors.ImageSharp to SkiaSharp (MIT) plus `SkiaSharp.NativeAssets.Linux.NoDependencies` (no fontconfig; the runtime image is Debian glibc and the RID-specific publish copies `libSkiaSharp.so` for linux-x64 and linux-arm64). ImageSharp 3.1.11 picked up six advisories, which fail `dotnet restore` under warnings-as-errors and blocked every PR. The fix, 3.2.0, adds a build-time licence check that fails Release builds - and so the Docker image - without a Six Labors key, which every source builder of a self-hosted product would then need. `AvatarService` is the only image-processing code. Behaviour is preserved and tightened: the declared MIME type and magic bytes are still checked, then the decoder-detected format must match the declared type (a RIFF header is shared by WebP, WAV and AVI); dimensions are read from the header and the 40 MP cap applied before any pixel decode; the decode must return `Success` (`SKBitmap.Decode` also accepts `IncompleteInput`, which would store a truncated upload as a partly blank avatar); output fits 200x200 without upscaling, is flattened onto white because JPEG has no alpha, and is always re-encoded so no uploaded bytes are stored. Decoder exception text is no longer returned to the client. `AvatarServiceTests` covers each path, including a header-only PNG claiming 2.5 gigapixels.
- 2026-12-29 - Transitive NuGet advisories cleared; `dotnet list package --vulnerable --include-transitive` is clean for every project. CI's restore audit only fails on direct packages, so transitive advisories accumulate silently - check with `--include-transitive` after dependency work. Microsoft.* packages moved 8.0.0 -> 8.0.34 and Npgsql.EntityFrameworkCore.PostgreSQL 8.0.0 -> 8.0.11 (Npgsql protocol-overflow SQL injection, Caching.Memory and IdentityModel DoS). `Microsoft.AspNetCore.Authentication.Cookies` 2.2.0 was removed: it is an ASP.NET Core 2.x package, cookie auth ships in the net8.0 shared framework, and it was the only path to `System.Security.Cryptography.Xml` 4.5.0 (via DataProtection 2.2.0). `System.Text.Json` is pinned to 8.0.6 in the Api project because the Azure SDK asks only for >= 6.0.9 and nothing else raises it once EF Core is patched; keep it on the 8.0 patch line. Test-only: Testcontainers 3.6.0 -> 4.17.0 (SSH.NET <= 2025.1.0, BouncyCastle) - 4.x obsoletes the parameterless builder constructors, so the image is passed to the constructor, and `UntilPortIsAvailable` became `UntilInternalTcpPortIsAvailable`; xunit 2.6.2 -> 2.9.3 (System.Net.Http / RegularExpressions 4.3.0). All 486 tests, including the Testcontainers integration suite, pass.
