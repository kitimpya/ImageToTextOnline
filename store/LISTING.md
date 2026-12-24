# Microsoft Store: what to enter

Copy each part into the matching box in Partner Center.

## 1. Before you start
1. Go to https://partner.microsoft.com/dashboard and register as an **individual** developer. Have your ID ready.
2. Choose **Apps and games**, then **New product**, then **MSIX or PWA app**.
3. Reserve the name **ImageToText Panda**. If it is taken, try **ImageToText Panda: File Converter**. A different name must also be changed in `store/AppxManifest.xml` (three places).
4. Open **Product management**, then **Product identity**. Copy these three values into `store/identity.json`:
   - Package/Identity/Name
   - Package/Identity/Publisher (starts with `CN=`)
   - Package/Properties/PublisherDisplayName
5. Save the change on GitHub. In a few minutes the **Actions** tab has a new `Microsoft-Store` download with `ImageToTextPanda.msix` inside.

## 2. Pricing and availability
Free. All markets. Visible in the Store.

## 3. Properties
- **Category:** Productivity
- **Does this product access, collect or transmit personal information?** Yes
- **Privacy policy URL:** https://github.com/kitimpya/ImageToTextOnline/blob/main/PRIVACY.md
- **Website:** https://github.com/kitimpya/ImageToTextOnline
- **Support contact:** https://github.com/kitimpya/ImageToTextOnline/issues

## 4. Age ratings
Answer the questions yourself, truthfully. These facts help:
- App type: utility or productivity.
- No violence, gambling, purchases, chat, accounts, location or advertising.
- The app **does** show pictures from the internet (Openverse and Wikimedia Commons). Adult search words and titles are filtered, but no filter is perfect. Say yes if a question asks about content from the internet.

## 5. Packages
Upload `ImageToTextPanda.msix`. Device family: Windows desktop.

## 6. Store listing (English, United States)

**Product name:** ImageToText Panda

**Short description**

A friendly panda that floats on your desktop and converts files in one click. Read text in pictures, turn PDFs into Word or Excel, sign PDFs, translate and more. Your files are converted on your own computer.

**Description**

Meet the panda that does your paperwork.

Select a file, click the panda and choose a tool. The converted file appears beside the original in seconds, ready to open, copy or share.

READ TEXT IN PICTURES
Copy the text from photos, screenshots and scans. Tilted and sideways pictures are straightened for you. Pictures of tables become spreadsheets, with merged cells kept.

CONVERT YOUR FILES
Turn PDFs into Word, Excel, JPG, CSV or HTML. Turn Word, Excel, PowerPoint, pictures, text and web pages into PDFs. Merge PDFs, change iPhone HEIC photos to JPG, and convert whole batches at once.

SIGN PDFS
Draw your signature, type it or use a photo of it. Drag it into place, add the date and save. Your original is never changed.

TRANSLATE PICTURES
Read a picture and translate its text. Choose from 11 languages. Each language is downloaded once and then works without internet.

CHECK BANK STATEMENTS
Turn a PDF statement into a spreadsheet. The app checks the running balance and highlights rows that do not add up.

MORE USEFUL TOOLS
Scan and create QR codes, scan barcodes, and find large, free-to-use pictures online.

PRIVATE BY DESIGN
No account, no advertising and no tracking. Files are converted on your own computer.

GOOD TO KNOW
Text read from pictures can contain mistakes, so please check important results. Sign PDF adds a visible signature, not a certificate-based digital signature. Word, Excel and PowerPoint files convert best when Microsoft Office is installed. Older .doc and .ppt files need Microsoft Office or LibreOffice.

**What's new in this version**

First release in the Microsoft Store.

**Product features** (one per box)
1. Copy text from photos, screenshots and scans
2. Turn PDFs into Word and Excel files
3. Turn pictures of tables into spreadsheets
4. Sign PDFs by drawing, typing or using a photo
5. Convert Word, Excel, PowerPoint and pictures to PDF
6. Merge PDFs and convert many files at once
7. Translate the text in pictures
8. Convert bank statements and check the balances
9. Scan and create QR codes
10. Light and dark mode, favourites and keyboard shortcuts

**Screenshots:** upload the four files in `store/screenshots` in number order.
1. Select a file, click the panda and pick a tool
2. Copy the text from any picture
3. Sign PDFs without printing
4. Light and dark mode

**1:1 app tile icon:** `store/listing-images/app-tile-icon-300.png`

**Search terms:** image to text, OCR, PDF to Word, sign PDF, JPG to Excel, file converter, HEIC to JPG

**Copyright:** © 2026, then your name or business name

## 7. Submission options

**Why does the app need runFullTrust?**

ImageToText Panda is a desktop app built with WPF. It needs full trust to: (1) read which files are selected in File Explorer when the user clicks the panda, so they can be converted without choosing them again; (2) save the converted file beside the original in the user's folder; (3) use Microsoft Office, LibreOffice, Edge or Chrome, when installed, to convert documents to PDF; (4) show a small floating window with a tray icon and optional keyboard shortcuts. The app does not install services or drivers, does not ask for administrator rights and does not send files to the developer.

**Notes for certification**

No account is needed. After starting, a round panda appears near the bottom right of the screen, and an icon appears beside the clock. To test: 1. Select a picture or PDF in File Explorer. 2. Click the panda. 3. Click Image to Text, or More Tools for all 33 tools. The X on the circle closes the app. While the circle is open, the app watches for a click outside it so it can close; it does not record clicks or keys. Internet is only used by Download Image, web address to PDF, and optional language downloads.
