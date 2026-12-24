"""Creates the sample files used by the tests."""
from PIL import Image, ImageDraw, ImageFont
import docx, openpyxl, pptx, qrcode, barcode, pillow_heif, os
from barcode.writer import ImageWriter
from docx.shared import Pt, RGBColor, Inches
from openpyxl.styles import Font, PatternFill, Border, Side
from reportlab.platypus import SimpleDocTemplate,Paragraph,Spacer,Table,TableStyle,PageBreak; from reportlab.lib.styles import getSampleStyleSheet; from reportlab.lib import colors; from reportlab.pdfgen import canvas
os.chdir(os.path.join(os.path.dirname(os.path.abspath(__file__)), 'samples'))
F=lambda s,b=False: ImageFont.truetype('/usr/share/fonts/truetype/liberation/LiberationSans-%s.ttf'%('Bold' if b else 'Regular'), s)
im=Image.new('RGB',(1000,620),'white'); d=ImageDraw.Draw(im)
d.text((60,50),'Meeting Notes',font=F(48,True),fill='black')
for i,t in enumerate(['The delivery arrives on Monday morning at nine.','Please bring the signed contract and the invoice.','','Thank you for your help with this project.']): d.text((60,150+i*46),t,font=F(28),fill='black')
im.save('note.jpg',quality=92); im.save('note2.png'); pillow_heif.register_heif_opener(); im.save('photo.heic')
inv=[['Item','Quantity','Price','Total'],['Hammer','4','350.00','1,400.00'],['Drill bits','12','85.50','1,026.00'],['Safety gloves','6','120.00','720.00'],['Measuring tape','3','210.00','630.00']]
im=Image.new('RGB',(1100,520),'white'); d=ImageDraw.Draw(im); xs=[40,420,620,820,1060]
for r,row in enumerate(inv):
    y=60+r*70
    for c,t in enumerate(row): d.text((xs[c]+14,y+18),t,font=F(28,r==0),fill='black')
for r in range(6): d.line((40,60+r*70,1060,60+r*70),fill='black',width=2)
for x in xs: d.line((x,60,x,410),fill='black',width=2)
im.save('table.jpg',quality=92)
qrcode.make('https://example.com/panda').save('qr.png'); barcode.get('ean13','590123412345',writer=ImageWriter()).save('barcode')
S=getSampleStyleSheet(); lorem='The quick brown fox jumps over the lazy dog while the farmer watches from the old wooden gate beside the river. '
g=TableStyle([('GRID',(0,0),(-1,-1),.5,colors.grey),('FONTNAME',(0,0),(-1,0),'Helvetica-Bold')])
SimpleDocTemplate('report.pdf').build([Paragraph('Annual Report',S['Title']),Paragraph(lorem*3,S['BodyText']),Paragraph(lorem*2,S['BodyText']),Spacer(1,12),Table(inv,style=g,colWidths=[140,80,80,90]),Spacer(1,12),Paragraph('Closing words after the table.',S['BodyText']),PageBreak(),Paragraph('Second page heading',S['Heading1']),Paragraph(lorem,S['BodyText'])])
SimpleDocTemplate('second.pdf').build([Paragraph('Another document',S['Title'])])
from reportlab.lib.pdfencrypt import StandardEncryption
c=canvas.Canvas('locked.pdf',encrypt=StandardEncryption('panda',canPrint=1)); c.drawString(72,700,'Secret words inside a locked file'); c.save()
c=canvas.Canvas('scan.pdf'); c.drawImage('note.jpg',30,450,width=530,height=328); c.save()
st=[['Date','Description','Debit','Credit','Balance'],['01/03/2026','Opening Balance','','','10,000.00'],['02/03/2026','Salary March','','55,000.00','65,000.00'],['05/03/2026','Rent payment to landlord','20,000.00','','45,000.00'],['09/03/2026','Supermarket','3,450.50','','41,549.50'],['12/03/2026','Transfer from Jane','','2,000.00','43,549.50'],['20/03/2026','Electricity','1,200.00','','42,349.50']]
ts=TableStyle([('ALIGN',(2,0),(-1,-1),'RIGHT')])
SimpleDocTemplate('statement.pdf').build([Paragraph('Example Bank Statement',S['Title']),Table(st,style=ts,colWidths=[70,200,75,75,75])])
bad=[r[:] for r in st]; bad[4][4]='41,000.00'; SimpleDocTemplate('statement_wrong.pdf').build([Table(bad,style=ts,colWidths=[70,200,75,75,75])])
w=docx.Document(); w.add_heading('Project Plan',0); p=w.add_paragraph('This plan has '); p.add_run('bold').bold=True; p.add_run(' and '); x=p.add_run('red text'); x.font.color.rgb=RGBColor(200,0,0); p.add_run('.')
for t in ['First step','Second step']: w.add_paragraph(t,style='List Number')
for t in ['Point one','Point two']: w.add_paragraph(t,style='List Bullet')
t=w.add_table(rows=0,cols=4,style='Table Grid')
for r in inv:
    cs=t.add_row().cells
    for i,v in enumerate(r): cs[i].text=v
w.add_picture('note.jpg',width=Inches(3)); w.add_page_break(); w.add_paragraph('Text on page two'); w.save('plan.docx')
b=openpyxl.Workbook(); s=b.active; s.title='Sales'; th=Side(style='thin')
for r in inv: s.append([float(v.replace(',','')) if v.replace(',','').replace('.','').isdigit() else v for v in r])
for c in s[1]: c.font=Font(bold=True,color='FFFFFF'); c.fill=PatternFill('solid',fgColor='16A34A'); c.border=Border(bottom=th)
s['D6']='=SUM(D2:D5)'; s.column_dimensions['A'].width=24
for r in range(2,7): s[f'D{r}'].number_format='#,##0.00'
s2=b.create_sheet('Codes'); s2.append(['Code','Name']); s2.append(['007','Bond']); b.save('sales.xlsx')
P=pptx.Presentation(); a=P.slides.add_slide(P.slide_layouts[0]); a.shapes.title.text='Welcome Slide'; a.placeholders[1].text='A short subtitle'
a=P.slides.add_slide(P.slide_layouts[1]); a.shapes.title.text='Main points'; a.placeholders[1].text='First point\nSecond point'; a.shapes.add_picture('note.jpg',5000000,4000000,width=3000000); P.save('slides.pptx')
from pypdf import PdfReader,PdfWriter
c=canvas.Canvas('plain.pdf',pagesize=(595,842)); c.drawString(72,760,'Please sign below'); c.save()
for n,f in dict(turned=lambda p:p.rotate(90),turned180=lambda p:p.rotate(180),turned270=lambda p:p.rotate(270),cropped=lambda p:(p.mediabox.__setattr__('lower_left',(-50,-30)),p.cropbox.__setattr__('lower_left',(60,100)),p.cropbox.__setattr__('upper_right',(500,800)))).items():
    wr=PdfWriter(clone_from=PdfReader('plain.pdf')); f(wr.pages[0]); wr.write(n+'.pdf')
q=Image.new('RGB',(900,400),(225,220,208)); d=ImageDraw.Draw(q)
for i in range(900): d.line((i,0,i,400),fill=tuple(int(v*(.6+.4*i/900)) for v in (225,220,208)))
d.line([(150+i*6,200+int(60*__import__('math').sin(i/6))) for i in range(100)],fill=(25,40,120),width=7); q.save('paper.jpg',quality=85)
open('data.csv','w',encoding='utf-8').write('Code;Name;Amount\n007;"Bond; James";1500.50\n042;Müller;99\n')
open('words.txt','w',encoding='utf-8').write('Karibu sana!\n\nThis is a text file with café and naïve words.\n'+lorem*30)
open('page.html','w').write('<h1>Hello page</h1><p>Some words for the PDF.</p>')
fr=Image.new('RGB',(1000,260),'white'); d=ImageDraw.Draw(fr); d.text((40,60),'The weather is beautiful today.',font=F(34),fill='black'); d.text((40,130),'We are going to the market.',font=F(34),fill='black'); fr.save('english.png')
# harder documents: merged cells, wrapped text, colours, two columns, centred titles
from reportlab.lib.units import mm; from reportlab.lib.styles import ParagraphStyle
P2=lambda t: Paragraph(t,S['BodyText'])
g=TableStyle([('GRID',(0,0),(-1,-1),.7,colors.black),('SPAN',(0,0),(3,0)),('SPAN',(0,2),(0,3)),('VALIGN',(0,0),(-1,-1),'MIDDLE'),('BACKGROUND',(0,0),(-1,0),colors.HexColor('#DBEAFE'))])
tb=Table([['Quarterly sales by region','','',''],['Region','Product','Notes','Sales'],['Nairobi','Drills',P2('Strong demand after the trade fair, with several repeat orders'),'120,500'],['','Saws','Steady','80,250'],['Mombasa','Drills',P2('New shop opened in the second month of the quarter'),'64,000']],colWidths=[80,70,200,70],style=g)
c1=ParagraphStyle('c',parent=S['Heading2'],alignment=1,textColor=colors.HexColor('#1D4ED8'))
SimpleDocTemplate('complex.pdf').build([Paragraph('Board Report',S['Title']),Paragraph('Prepared for the annual meeting',c1),Paragraph('This paragraph has <b>bold words</b>, <i>italic words</i> and <font color="#DC2626">red words</font> inside a normal sentence that is long enough to wrap on to a second line of the page.',S['BodyText']),Spacer(1,8),tb,Spacer(1,8),Paragraph('After the table comes a short closing line.',S['BodyText']),Paragraph('Signed by the chair',ParagraphStyle('r',parent=S['BodyText'],alignment=2))])
import subprocess; subprocess.run(['pdftoppm','-r','130','-png','-singlefile','complex.pdf','complex'],check=True)
subprocess.run(['pdftoppm','-r','200','-jpeg','-singlefile','statement.pdf','statement_scan'],check=True)
Image.open('note.jpg').rotate(90,expand=True).save('sideways.jpg')
