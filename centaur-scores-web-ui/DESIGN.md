## Management UI

The management UI is a very simple front-end that offers the following functionality, on top of what's designed in the root project design documentation [DESIGN.md](../documentation/DESIGN.md)

### Requirements

1. The management UI is very simple and clean and easy to maintain
2. The management UI makes use of as many standard browser controls as possible
3. The management UI is written in Svelte with TypeScript
4. The management UI is mobile friendly
5. The management UI will have a top-level menu (may be in a hamburger menu or in a bar at the top of the screen)
   1. When in a bar, it will contain the logo and name configured for the current tenant; clicking that will take the user back to the home screen.
6. The live scoring pages do not show a top-level menu or similar header 
7. All times stored in the database and communicated on the API are UTC
8. All times stored in and read from the UI are local times
9. When a date is selected or modeled it's timezone agnostic, meaning that it's that date in ALL timezones

### Use cases

#### UC1 - Language selection

As a user, at any point in time I can switch display langauge for the application. I can switch between English and Dutch using a simple drop-down initiated via the top-level menu. The system will remember my last chosen language in local storage and will use that again the next time I use the application.

#### UC2 - User is not logged in

As a user, when I am not logged in, all I get to see is a login screen.
On the login schreen I can via a dropdown select the tenant I want to log into.
If I have previously logged in, the system will have stored the last tenant I logged into in the browser's local data and will automatically select that for me
On the login screen I enter my username and password.
Having done that the Login button is enabled and I can press that button to log in.
If login is succesful, I will be taken to the Tenant Home screen.
If login fails, an error is displayed in the login box indicating that login failed and the focus moves to the username field.
After login, my username will be shown in the top-level menu, as well as a log out button.

Technically, when I am logged in the system will store the active bearer token in the local storage. The system can check that token for validity to determine if I am logged in. When at any point in time the token gets rejected by the backend, the system will delete it and send me back to the login screen. Token refresh is not available yet.

#### UC3 - User wants to log off

As a user, when I want to log off in I can access a function in the top-level menu to log off. This will remove the saved bearer token and refresh, causing me to be directed back to the login screen.

#### UC4 - Tenant home screen

As a user I can see and manage tenant data from the tenant home screen. On the tenant home screen I have the following sections available:
1. A clickable list of "Currently open matches" showing all matches that are active now
   1. Clicking a match will take me to the Match's home screen
   2. There is a "deactivate all" button that will toggle all these matches to inactive
2. A clickable list of "Upcoming matches"
   1. A list, sorted on date, with matches configured for today and the next few weeks - the first planned matches in the same order as the matches list (open matches are already in the list above)
   2. Clicking a match will take me to the Match's home screen
   3. There is a "see all" button that will take a user to a screen with a clickable list of all past, present and future matches for the tenant
3. A clickable list of active competitions
   1. A competetion is active when the date range (partly) overlaps with today
4. A clickable list of active participant lists
   1. With a "see all" button to open a the "lists of participants" management screen
5. A function-button container or menu for
   1. Managing categories
      1. Clicking this shows the UC5 category management screeen
   2. Managing match templates
   3. Managing lists of participants
   4. Managing matches
   5. Managing competitions
   6. Managing sub-tenants, provided I am tenant administrator for this tenant

#### UC5 Category management

As a user, when Iam logged in and have sufficient rights, from the Tenant Home screen I can select a function to manage categories this takes me to the category list.
That list is ordered alphabetically by default. There is a button above the list that allows me to add a category.

Opening any category allows me to Add/Remove values or even delete the category if it's not used.

Once an category is used by a match it can't be deleted anymore, otherwise there is a "Delete this category" button.

#### UC6 - User wants to set up a match template

As a user, from the Home screen I can select a function to manage match templates.

This will take me to a page that lists all match templates I have created for my tenant. These are listed in alphabetical order, and on the list I see the template name, the participant mode and the participant list's name if set.

This will take me to a page where I can then set up a match template. I can:
- Set a name for the template (e.g. CLubcompetitie 18 meter 3 pijl)
- Select a participant list that participants should come from
- Set a participant-selection mode for the score entry devices
  - Restricted to match
  - Restricted to a specific source list
  - Restricted to a specific source list, allowing adding unlisted participants
  - Only unlisted (ad-hoc match)
- Select the catgeories for this type of match and place them in the correct order
- Define the scoring "keyboard"
- Define an ordered list of standard score-entry devices that are created with each match using the template
- Define per category rules for which keyboard elements are disabled
  - e.g. For the categorynode "Compound" from the "Discipline" category the value kys with ID '5', '4', '3', '2', and '1' are not available.
- Define the scoring rules for calculating the match result
- Define the live scoring scopes

#### UC7 - Managing lists of participants

As a user I can navigate ot the participans list management screen by pressing the button on the tenant homepage. As a user the participant list screen allows me to CRUD lists of participants.

Participant lists have as metadata a name and an indication of whether they are still active.

Inactive participant lists are only shown in the full list we see when we click the function button or when we go via "Show all". The list is sorted so active lists are on the top, next by name. Inactive participant lists are rendered visually different, but are clickable nonetheless, opening their details and are later in the display order than the rest.

Clicking a list takes me to the details screen that allows me to edit the list's metadata and to manage the participants on the list. Participant list details consist of a metadata editor, and a list members editor. Users with sufficient rights can edit and save the metadata. The participants list shows all participants in the list, ordered by last name. Participant lists in context of matches always show all relevant category values also, where the relevant values are the ones identified in the match definition, in the order identified there. So we could have Pieter-Bas IJdens (Recurve/Klasse C) in the participant list when I need to select an archer.

Clicking (or touching) a participant shows a screen with:
- Their metadata as defined in the model, editable when the user has sufficient privileges
- The current value for each category, with the possibility to change it if the user has the rights.
- Whether they are still active or not (inactive participant list members are not shown in selection lists, they are shown in results and other lists)

In order to save, all values should be filled in.

From the single participant editor it's easy to return to the participant list. Goiing to the tenant homepage is also trivial.

Managers and administrators can export a participant list to an Excel workbook, and import one back, from the list's detail screen (Viewers do not see these options). Export produces a `Data` sheet/table (Number, Name, Last name, Active, then every tenant category alphabetically; missing/unknown category values show as "Unknown"/"Onbekend") sorted active-first then by last name/name, plus a `Metadata` sheet with one lookup table per category (used to constrain the Data sheet's category columns to valid values via dropdowns) - column headers and the "Unknown" constant follow the signed-in user's language. Import reads a file in that same shape, auto-detects English or Dutch headers, and reconciles rows against the list by federation number: a matching number updates that participant, anything else (including any row without a number) is added as a new participant. Import never removes participants missing from the file.

The participant editor has a "Generate" button flush against the right of the federation number field: it fills in a temporary federation number, `CS` followed by 10 random digits, that is not used in any participant list or personal best list in the system. A participant list member added without a usable federation number (empty, only spaces, or zero) gets such a number automatically - from this screen, the API or an Excel import. Free (unlisted) match participants never get one: free entry is unmoderated, so their number stays exactly as entered until they are added to the participant list ("Add to {list}"), which assigns a number if needed. When an existing participant's non-empty federation number is changed and saved, and the personal best lists of the tenant (possibly owned by a super tenant) contain entries under the old number, a dialog shows how many there are with the 50 most recent (date, score, discipline, match classifier) in a scrollable list, and offers "Save and update entries" (moves them to the new number), "Save without updating", or cancel. Changing a number through the API never touches personal best entries. When a participant of a closed match is linked to a (new or different) list participant - "Add to {list}" or replacing the participant - the personal bests are reprocessed: the previous participant's entry from this match is withdrawn and the result is registered for the new one.

#### UC8 - Managing matches

Selecting that function, or selecting show all will take the user to the list of matches for the tenant.

The list shows for each match the name, date and number of participants currently assigned.

The list will be ordered such that the currently active matches are always on top, rendered visually different (active)

Next are all current and future matches not shown yet, ordered by date, ascending.

Next are all past matches; visually different ordered by date, ascending.

Above the list there is a toolbar with options to add a match and a filter to filter the list on "Only future matches" or "Only past matches". There is a text field that can be used to filter the list (on name)

Alongside the filter options for the list of matches , there is an option to add a new match to the system.
When adding a new match, the user must enter a name and a date, and optionally can select a template or can define the match from scratch. Selecting a template will pre-configure all templated options and then take the user to the single-match view. Not selecting a template will take the user to the match editor and the user can define all match settings ad-hoc.

Clicking or touching a match from the list of matches navigates to the matches homescreen.

On this screen the user can, given sufficient privilege:
- Activate or de-activate the match
- Open a printable screen with QR codes encoding the URLs for all scoring devices, with LARGE QR codes placed in a bordered block with in that block the name of the match plus the name of the scoring device the code is for. At most 4 codes should fit on an A4.
- See the match metadata and update it.
- See all participants in a list (remember: Participant lists in context of matches always show all relevant category values also, where the relevant values are the ones identified in the match definition, in the order identified there. So we could have Pieter-Bas IJdens (Recurve/Klasse C) in the participant list when I need to select an archer.)
  - That list can be shown sorted by name, or sorted by score
  - That list can be grouped by the match-categories, or grouped by the assigned "Score Device" (there is one Unassigned group at the end of the list)
- Add participants
  - Either select from the list
  - Or add details (name, lastname, categories, federation number)
- Touching a participant opens their details. Allowing to:
  - select a different participant from the list
  - or remove the selected participant and enter details manually for a local participant
  - see all entered score values (one line per end, then total per end, then subtotal, then subtotal for group, 
  - edit all entered score values
  - quick-set a 'total' for an archer; system will auto-fill the score values by equally dividing the lowest possible (last in the keyboard list) values

Because of the vast amount of options available, the match's main screen is the full list of participants (see specs) and there are function buttons at the top of the page to edit the match metadata, edit the scoring devices, see the scoring device QR codes, and see the results.

The match metadata screen is like the match template screen also allows assigning users as match admins.

The results function is a dropdown button, with a dropdown value per configured result scope, taking the user to the full results link for the match, including the scope.

##### Quick lane editor

The devices page ("Devices and lanes" / "Apparaten en baanindeling") has a "Quick edit" / "Snel bewerken" button that opens a full-width lane editor (`/matches/{id}/devices/quick-edit`). The button is only offered on devices with a mouse (HTML5 drag and drop does not work on touch screens). The editor page shows only the app's top navigation and a "Close editor" / "Editor sluiten" button back to the devices page (which then reloads); there is no save button, because every change is written to the server straight away through the regular participant/device endpoints.
- Three columns, each scrolling on its own so everything fits on one screen:
  - Left: the archers not on a lane slot, as compact cards in as many columns as fit. An archer who already has a device keeps it while in this list (shown as a badge); an archer whose lane could not be placed shows "was 11B".
  - Middle: the lanes ("Baan 1", "Baan 2", …) that are not on a device, two per row, each with four slots A-D. "+ Lane" adds the next number; lanes are numbered automatically and cannot be reordered.
  - Right: the devices, two per row, each holding the lanes dropped on it. "+ Device" immediately adds "Device {n}" / "Apparaat {n}" (n = its position); a device is renamed in place and reordered by dragging its handle onto another device.
- Two pickers above the columns choose the lane-check categories ("same per lane", "different per device"); it is the same choice as on the devices page, so changing it in one place changes it in the other. Archer cards and lane slots show the archer's values of both; a lane header shows its "same per lane" value(s), with ⚠ when they differ.
- Dragging: an archer onto an empty slot (an occupied slot refuses the drop; drag its archer back to the left list first), an archer back to the left list, a lane onto a device or back to the middle, a device onto another device. An archer only changes device through the lane they are on.
- What is stored: each archer's lane (`11A`) and device - nothing else. Placing an archer on a lane gives them the lane's device (or no device for a lane in the middle); dragging a lane onto a device moves its archers to that device; taking an archer back to the left list clears their lane and device. After a change on a device, its archers are ordered by lane and slot.
- On opening, the editor is rebuilt from that data: archers with a lane `{number}{A-D}` are put on that slot; a lane belongs to the device of its archers, devices taking precedence in device order. An archer on a slot that is already taken, or on a lane that belongs to another device, is shown in the left list instead (their lane is only changed once they are moved). Lanes 1 up to the highest lane in use are shown, so empty lanes at the end are not kept and have to be added again.

##### Printable pages

Everything meant for paper - match results (per scope), the lane sheet (devices page), scorecards, scoring device QR codes and competition results - follows one pattern:
- The page opens inside the normal site chrome and page navigation (never in a new tab), presenting its content in a way that suits the screen, on desktop and on mobile.
- Next to the page's other header buttons there is one "🖨 Print this" button. When the page has print-only options it opens an options dialog whose "Print" button prints the current page with those options; the answers are remembered (per browser) for the next print of the same match/competition. Pages without options print straight away.
- Printing prints only the printable content (no header, navigation or controls), in the paper layout, which follows the orientation chosen in the browser's print dialog. The lane sheet is the exception: it is always portrait, on the paper size chosen in its print dialog.
- Match results (per scope) and competition results share one report format (see the competition results section below): the match's scope blocks become the groups, each row showing position (`*` when a tie-breaker is needed), name (★ above personal-best target), the scope's second line plus the per-arrow average as detail, and the score. Both offer the same print options - the paper size, an extra detail line, and a font size (100% to 200%; 141% prints an A4-proportioned report on A3) - remembered per match or competition.
- Scorecards (options: categories to show, an extra line under the match name, one card per group of ends, all text and lines in pure black for low-quality printers (the logo keeps its colours), which archers - a collapsed list showing how many are selected) print four per page: a 2×2 grid in portrait, four side by side in landscape; in both the score grid grows to fill the card's height (rows up to 1.5 cm, larger digits when there is room). Each card shows the archer's lane (e.g. `3A`) in a box in the top-right corner (an empty box when no lane is assigned), thick lines frame the arrow columns, the two total columns and the edges of the grid, and below the grid boxes for the total score and the total number of 10s and 9s - filled in when the match already has scores.

#### UC9 - Exporting matches

Matches can be exported to CSV, where each row contains:
federation number, full name (or last name if full name not set), (next, one category value per column), score group 1, ..., score group n, total, equalizer 1, equalizer 2, ...

Export is initiated from the "Import/Export" group of the match's ⋯ menu ("Export as CSV"); that group is available on the match homepage and on every page below it.

The same "Import/Export" group holds "Export lane assignments to Excel" (the devices page is titled "Devices and lanes" / "Apparaten en baanindeling"): a printable check-in sheet with one bordered block per lane number, one row per lane letter (all blocks equally many letters), columns lane / present (to tick off) / letter / federation number / name / match categories, followed by a block of archers without a (valid) lane.

#### UC10 - Deleting a match

tenant admins can delete matches from the match homepage. This does require confirmation.

#### UC11 - Managing competitions

Selecting the function will take the user to the list of competitions.

The order of that list is such that the currently relevant competitions are at the top of the list, visually different from future competitions (shown next) and past competitions (shown last); when start dates overlap, sort order is secondary by name.

I don't see a reason yet to filter the list, but should for consistency allow filtering on past, active, future and allow searching on title, as we do for matches.

Selecting a competition takes the user to the competition's homepage.

A user can add a competition by provided the competition's name, start date and end date. After choosing to add the competition, the user is taken to the competition's homepage.

#### UC12 - Deleting a competition

Tenant admins can delete competitions from the competition homepage. This does require confirmation.

#### UC13 - The competition homepage

Show the list's metadata and allows editing this and storing the result.
- When the date(s) change it may be required to re-load the list of qualifying matches.

Shows the list of rounds, in the order defined in the database.
- Allows adding a round, deleting a round, editing a round and re-ordering a round.
- When adding or editing a round, the user can change the round's long name and short name.
- The round list also shows the matches assigned per round.
- We'll use the same style of list for the rounds as we used for devices in the match view.
- We'll follow the same pattern for adding matches to a round that we followed for adding match participants to devices, so we have an add butotn that toggles showing a match selection dropdown. In that dropdown matches are sorted by their date(s), newest first. We'll only show matches that have a date that falls within the competition period.
- Note that matches may be added to the same competition multiple times (in different contexts)

Shows the grouping configuration
- Allows configuring the categories that are used for grouping the competition results by.

Shows the list of scoring rules that are in place
- Rules can be added or removed
- Rules can be re-ordered
- A rule has a name
- A rule refers to a subset of all rounds defined (RoundIdsJson)
- In HighestScores it defines the number of scores that are added to calculate the total score. If there are more than this many non-zero scores in the included rounds, it uses only this many for the calculation. In the result-list the scores that havenot been used are rendered in a strikethrough format.
- In MinimumScores it defines the minimum number of scores a user should have to qualify for the results at all. Participants with less scores than this will be disqualified for the competition; their scores will be included in the result list, but they will not be assigned a position and will be placed in the results below the lowest qualifying participant in their group.
- Only participants that are actually in a participant list are included in the results. It does not really matter which list, but ad-hoc participants are not part of the competition result. 
- In Aggregation it defines how the score for a round is calculated. 
   - When Aggregation is "f1" then to calculate a round score:
      - Per match, the results of all participants that match the competition's grouping are selected
      - These are sorted as they are for UC17, including the tiebreakers
      - Then each archer that ends on #1 position gets 12 points
      - ... each archer that ends on #2 position gets 10 points
      - ... each archer that ends on #3,#4,#5,#6,#7,#8 and #9 position gets 8,7,6,5,4,3 and 2 points respectively
      - ... all remaining archers with a non-zero score get 1 point
      - intentionally saying each archer because two archers may be on #1 position, in hwich case we'll skip #2
      - That point score is the score that's used for the match when calculating the archer's score for that competition rule.
   - When  Aggregation is "total"
      - The match's total score is the score for the archer in this competition round
   - Some participants will parttake in all matches, but most will not. When gathering scores, per participant, per rule, per round store the score. Do not create multiple records for the same paarticipant...

To calculate the result for a group:
- Add up the score for all scoring rules for all participants in that group
   - Keep track of the scores for the individual matches though, including information about which ones are not used in the result
- Order the results descending by that total score
- If two participants have the same total score, use as tie-breaker
   - the count over all matches in the competition of the number of times they hit an arrow with an X key-id
   - then, the count over all matches in the competition of the number of times they hit an arrow with a 10 key id
   - then, the count over all matches in the competition of the number of times they hit an arrow with a 9 key id
   - and so on until 1.
 - If even the number of 1s is identical, the archers are in the same place in the competition.
 - Assign position numbers using the same algorithm we use for UC17 - Live scoring

The results can be shown by pressing the "Results" button, which will navigate to a **printable** page (see "Printable pages" under UC8)
  - Results have a header with the current date, ideally on each printed page
  - Result-rows show the position and the name of the participant and an asterix when participants truly are in the same place
  - Result-rows show all scores for all participants (with an entry in the participants for the tenant) for all rounds
  - Result-rows show the total score for each element in the scoring rules per participant
  - Results are grouped by the categories defined, the groups are presented sorted alphabetically
  - The printed layout is compact and always two columns, portrait or landscape:
    - A report header with the tenant logo, competition name, competition start/end dates, and the print date: repeated on every printed page.
    - The body is a stream of equally high units: a group header, then its ranked participant rows. A row shows the rank (or `–` when disqualified/unranked) on the left, the total on the right, and in the middle the name (semibold) plus, in small print, one block per scoring rule: `name (rule total): value value …` listing the value the rule aggregated for each of its rounds (raw score, or f1 points for an f1 rule), `–` for no score, strikethrough for a score the rule did not count. Every scoring rule starts on a line of its own, and rows get at least as many detail lines as there are rules. Detail text that doesn't fit is truncated with `…`.
    - The printed report is pages of two columns, read page by page; a column never ends on a header. The pages are computed for the paper size picked in the print dialog (A4, A3, A5, Letter, Legal; remembered for all printable pages), for both orientations. On screen the stream is split in half over two columns instead (one column on narrow screens). The print dialog (remembered per competition) also has a checkbox that gives every row one extra detail line (3 instead of 2), and a font size option (100%–200%, 141% = the A4 layout on A3 paper) that scales every printed size.
  - Results are ordered per group as defined
    - disqualified participants are put in a list-position as defined before; their total score is shown as 'n/a'
    - disqualified participants do not have a position number, it renders as '-'

#### UC14 - Profile management

As a loged-in user I want to be able to change my profile details such as my real name, my e-mail address and my password. 

I do this by selecting my username from the top menu, this acts like a button taking me to my profile page where I can change these data.

This screen is split into two sections, each with their own save button. One for the details like real name and e-mail. The other for changing the password. To be able to do that you must provide the user's current password. There is no API endpoint for that, so make sure that's added.

This function must also be available on mobile, where the user's name.

#### UC15 - Tenant administration

As a tenant administrator for the tenant that I am logged into, from the tenant's home screen I can select a function to manage sub-tenants for my current tenant.

When selecting this function, I navigate to a page showing me all sub-tenants of the current tenant. Clicking a sub-tenant from that list will show me an editor for the details for that sub-tenant being the name and logo image.I can see the current image or upload a new one. This should be a small image and can either be a SVG or a PNG. The preferred aspect ratio is 1:1 and the file size should not exceed 256KB.

The changes will be final when I save them.

Note: When for the tenant I am logged into a logo image is available then this image is shown in the header instead of the made-up avatar.

I also have an option on this screen for deleting the tenant and all its data, that has a very clear confirmation dialog telling me that this is final and not recoverable.

#### UC16 - Account management

Pressing the accounts button on the overview will take me to a page where I can see a list of accounts that are currently created inside this tenant. 
I can only access this page when I am a tenant administrator for this tenant.
For each account I list the account name, the real name, and the authorization level in this tenant.
Selecting an account from the list allows me to edit its details. I get an editor viiew for the real name, e-mail address, password, and account authorizations.
I can change these values and save.
I cannot change my own authorizations.
Only when the password field is non-empty it's used to set a new password for the user.
The page has the regular navigation for returning to the list or from the list to overview.

At the top of the list, consistent with the other lists in the system there is an Add Account button, which asks for an account name and then creates the unprivileged account opening the account editor on that single account. If creating the account fails, show an error and keep the add-screen open.

Note that errors from the UI should be coded, and the code should determine which text is shown so the UI can display an appropriate error message. This should also be done for login and documented in our memory both on this side as well as on the API side.


#### UC17 - Live scoring

Note: Two special endpoints, free of authorization, exists on the backend:
GET /live-scoring/match/{scope} that returns a list of all active matches for that scope across all tenants, for each match the match ID, the date and the name are returned.
GET /live-scoring/match/{scope}/{match-id} that returns the live-score data for the match given the scope, regardless of which tenant owns the match.

As a user (or narrowcasting system) from a web-browser I can navigate to the web-ui at the relative url `/narrowcast/{scope}` where `{scope}` is a text-string. This shows live results for every tenant that has a currently open match using that scope name, not just one tenant.

When I do so, then the system will check if there are any currently live (active) matches, from any tenant, that have rules for the specified scope.

*START* The system will use the `GET /live-scoring/match/{scope}` endpoint to load the list of active matches.

- If there are no matches then the system will display a simple message on a white background "There are currently no active sessions. Will check again in {time remaining} seconds." where {time remaining} starts at 30. When the timer reaches zero, will go to *START*, check again etc..
- If there are one or more active matches the system will display a result page for each of those, one at a time, switching to the next one when the current page times out. 
- The `GET /live-scoring/match/{scope}/{match-id}` endpoint will return how long the page should be displayed as well as a list of results to display.
   - When the end of the list is reached, the system will go to *START*, re-load the list, display, and so on. 

The result-page rendering:
- A separate css class will be used for the .live-scoring page.
- The result-page will be displayed full screen inside the browser window, it will always without scroll bars and will not be scrollable.
- The page will have a white background.
- At the bottom of the page there will be a "progress bar" of very limited height showing how much of the current page timeout has passed (no text)
- At the top of the page there is a full width header, vertically filling exactly about 6% of the available vertical space.
   - The header shows on the left the tenant logo and name
   - The header shows on the right the match date
   - The header shows in the middle the match's name 
- When in landscape mode, the page will have 3 columns. When in portrait mode the page will have 2 columns.
   - The fill-direction of the page is to first fill a column entirely then move to the next column
   - A column will never end with a block header
   - The page will be filled block by block. Each block is built as follows:
      - The name of the block
      - The entries are shown in multiple columns:
         - Leftmost in a fixed-width column the entry position
            - If the entry is marked as as `.needsTieBreaker` then the position number is followed by a *
         - Then two lines of data; filling all available space horizontally
            - Line 1 is rendered bold and shows `.line1`
            - Line 2 is rendered in a smaller font, non-bold showing `.line2` or not shown then .line2 is empty.
         - Then in a smaller font the `.average` - but only if not `null`
         - Finally the `.score` value.
     - A column must never end with a header.
     - Headers with no entries are not rendered.
   - Layout is a strict grid, not free-flowing text: a category header and a result entry each
     occupy exactly 1.0 "grid unit" of height. Of a result entry's unit, 68% is line 1, 28% is
     line 2, and the remaining ~4% is padding. The unit height (px) is computed client-side from
     the actual available height divided by however many rows one column needs to hold - without
     scrolling - a fixed 48-participant capacity plus the category headers required to reach the
     first 48 of them. This capacity is always assumed to be 48, even when the match has fewer
     participants, so unit height/font size stay consistent across matches and only shift with
     how many categories are in play, not with how many people showed up - a 6-participant match
     is not blown up into a handful of giant rows. Font sizes for
     both lines and the header are derived from that unit height, then capped separately by
     available column *width* (assuming ~20 characters for a name, ~24 for a header) - name/
     header text can otherwise get wide enough to overrun its column at very tall row heights,
     given the column count doesn't shrink just because a match is small; the same logic caps
     the position/average/score font from ballooning past its narrower columns. If the actual
     entry+header count exceeds the 48-participant capacity, extra columns are appended beyond
     the 2/3 baseline (same per-column width) and the page auto-scrolls horizontally over the
     page's timeout duration, reaching 100% scroll when the countdown reaches zero. Column
     assignment is computed explicitly (not via native CSS multi-column/`column-count`), since
     the browser's own column-breaking heuristics do not reliably agree with this arithmetic -
     they can strand a header alone or place a row in an area the page never reveals via scroll.
     See `LiveScoringView.svelte`'s script for the implementation constants (font/glyph-width
     calibration in particular is font-specific and was tuned against the app's actual font).
 - A data model sample for the score endpoint therefore is:
   ```JSON
   {
      "timeout": "15",
      "logo": "(the logo-image)",
      "tenant": "Name of the Tenant",
      "matchName": "Name of the Match",
      "matchDate": "2027-09-01",
      "blocks": [
         {
            "name": "Recurve, Dames, Klasse A",
            "entries": {
               {
                  "position": 1,
                  "needsTieBreaker": false,
                  "line1": "Pieter-Bas IJdens",
                  "line2": "270,187 | 8x10, 7x9",
                  "average": 9.12,
                  "arrows": 45,
                  "score": 457
               },
               {
                  "position": 2,
                  "needsTieBreaker": true,
                  "line1": "Bob IJdens",
                  "line2": "270 180 | 9x10, 5x9",
                  "line3": "Personal best",
                  "average": 9.0,
                  "arrows": 45,
                  "score": 400
               }
            }
         }
      ]
   }
   ```

The `/live-scoring/match/{scope}/{match-id}` endpoint should be built in such a way that it follows the rules defined for that live score template. The algorithm to get to the grouped entries should be:
- For every participant, calculate their total score and their per-arrow average. 
- Check the scope for which group categories to use, and create one group for each n-tupe of categories. The name of the group is the concatenation of category values, in the order the categories are put in the match metadata.
- For each group, sort the scores according to the scoring rules for the match.
   - Assign position numbers starting at 1 to the sorted results. We're always sorting on score and count descendingly.
   - Do not pre-calculate all tie-breakers, instead only calculate a tie-breakers when you actually need them. 
     When using a tie-breaker "remember it", so it can be added to the line2 output if requested in the scope configuration.
   - When after applying all scoring rules archers are still at the same position in the sort, they will receive the same position in the results, BUT, needsTieBreaker will bet set to true.
     In that case the next number is skipped, so if 3 people are in position 1, then the next position is position 4.
- When creating the group entries:
   - Set position
   - Set needsTieBreaker
   - Set line1 to the full name
   - If "Include group score line" is set line 2 to the comma-space-separated concatenation of the group running totals
   - If "Include equalizer line" is set add to line2 the equalizers used, so e.g. "(457 + 9x10)
   - If include "Include personal best" line is set, then add to line 3 the static text "personal best is not supported yet" -- this is a feature we will add soon but not now.

This way we should end up with a good looking results page that we can lightweight narrow-cast to the smart TV screens that we have for displaying the live scores.

#### UC18 - Publishing results

On the settings page of a match (below the narrowcasting options) and at the bottom of a competition page, a manager can choose to "Publish the results at slug ____". The slug is normalized (lowercase, letters and digits, other characters become dashes) and the resulting public link is shown below the setting while it is enabled. A slug already used by another match or competition (of any tenant) is rejected with a validation error and nothing is saved. A second option, "Include results of matches that are still active" (on by default), decides whether the public page already shows results of open matches - marked as provisional - or only of closed ones (an open match then shows that it is still in progress).

Published results are shown at `/results/{slug}` to anyone, without logging in, and must never be indexed by search engines (robots meta tag plus `X-Robots-Tag` from the API and nginx). The API endpoint behind it is rate limited per caller and briefly cached.

- Match: the results without grouping, or grouped as configured in the match's narrowcast profiles. Profile names are not shown, only the category values; profiles using the same categories are shown once.
- Competition: grouped as the competition defines, or one list of everyone (ordered on average per arrow descending, then federation number, then full name). Columns: position (if any), federation number, name, average per arrow over all counting matches, all match scores (`-` when the archer did not take part, struck through when the score does not count towards the total; stacked on mobile, aligned in columns on desktop) and the total. With F1 scoring the total shows the total match score followed by the F1 points in brackets, and match scores show their F1 points in brackets too - in the ungrouped view as well.

### Advanced use cases, future work

#### UCA1

To the participants list, when editing a member add to the view a list with all matches that the participant parttook in, including their score and average for that match.
