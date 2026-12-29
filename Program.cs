using System;
using System.IO;
using System.Data;
using System.Drawing;
using System.Windows.Forms;
using System.Globalization;

class Program
{
    [STAThread]
    static void Main()
    {
        Application.EnableVisualStyles();
        try
        {
            string folder = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"SimpleExpenseTracker");
            Directory.CreateDirectory(folder);
            using(var db = new Database(Path.Combine(folder,"expenses.db")))
            {
                var tracker = new Tracker(db);
                while(true)
                {
                    using(var login = new LoginForm(tracker))
                    {
                        if(login.ShowDialog()!=DialogResult.OK) break;
                        using(var home = new HomeForm(tracker,login.Username))
                            if(home.ShowDialog()!=DialogResult.Retry) break;
                    }
                }
            }
        }
        catch(Exception ex) { MessageBox.Show(ex.Message,"Expense Tracker"); }
    }
}

// Shared styling and button error handling for both windows.
class ScreenForm : Form
{
    protected Color navy = Color.FromArgb(24,43,67);
    protected Color teal = Color.FromArgb(0,117,104);
    protected ScreenForm()
    {
        Text="Expense Tracker";
        Font=new Font("Segoe UI",10);
        BackColor=Color.White;
        ForeColor=navy;
        StartPosition=FormStartPosition.CenterScreen;
        FormBorderStyle=FormBorderStyle.FixedSingle;
        MaximizeBox=false;
        AutoScaleMode=AutoScaleMode.Dpi;
        AutoScaleDimensions=new SizeF(96,96);
    }

    protected T Place<T>(Control parent,T control,int x,int y,int width,int height) where T:Control
    {
        control.SetBounds(x,y,width,height);
        parent.Controls.Add(control);
        return control;
    }

    protected Label Caption(Control parent,string text,int x,int y,int width,int size=10)
    {
        return Place(parent,new Label {Text=text,Font=new Font("Segoe UI",size,
            size>10 ? FontStyle.Bold : FontStyle.Regular)},x,y,width,size*2+9);
    }

    protected Button ActionButton(Control parent,string text,int x,int y,int width,Action action,Color color)
    {
        Button button=Place(parent,new Button {Text=text,BackColor=color,ForeColor=Color.White,
            FlatStyle=FlatStyle.Flat,Cursor=Cursors.Hand},x,y,width,38);
        button.FlatAppearance.BorderSize=0;
        button.Click += delegate {
            try { action(); }
            catch(Exception ex) { MessageBox.Show(this,ex.Message,"Expense Tracker"); }
        };
        return button;
    }
}

class LoginForm : ScreenForm
{
    TextBox name=new TextBox(), password=new TextBox();
    public string Username { get { return name.Text.Trim(); } }

    public LoginForm(Tracker tracker)
    {
        ClientSize=new Size(420,395);
        Caption(this,"Expense Tracker",36,28,350,22).ForeColor=teal;
        Caption(this,"Sign in or create a local account.",38,84,350);
        Caption(this,"Username",38,130,340);
        Place(this,name,38,157,344,30);
        Caption(this,"Password  (8+ characters)",38,204,344);
        password.UseSystemPasswordChar=true;
        Place(this,password,38,231,344,30);
        AcceptButton=ActionButton(this,"Sign in",38,300,150,delegate {
            tracker.Login(Username,password.Text);
            DialogResult=DialogResult.OK;
        },teal);
        ActionButton(this,"Create account",202,300,180,delegate {
            tracker.Register(Username,password.Text);
            tracker.Login(Username,password.Text);
            DialogResult=DialogResult.OK;
        },navy);
    }
}

class HomeForm : ScreenForm
{
    Tracker tracker;
    TabControl tabs=new TabControl();
    DataGridView expenses, categories, report, recent;
    TextBox description=new TextBox(), categoryName=new TextBox();
    ComboBox category=new ComboBox();
    NumericUpDown amount=new NumericUpDown();
    DateTimePicker date=new DateTimePicker();
    Label total, count;
    int expenseId, categoryId;

    public HomeForm(Tracker service,string username)
    {
        tracker=service;
        ClientSize=new Size(920,590);
        Caption(this,"Expense Tracker",24,13,340,19).ForeColor=teal;
        Caption(this,username,530,25,230).TextAlign=ContentAlignment.TopRight;
        ActionButton(this,"Sign out",782,15,115,delegate { DialogResult=DialogResult.Retry; },navy);
        tabs.SizeMode=TabSizeMode.Fixed;
        tabs.ItemSize=new Size(155,38);
        Place(this,tabs,22,73,876,496);
        BuildDashboard();
        BuildExpenses();
        BuildCategories();
        var page=Page("Reports");
        Caption(page,"Spending by category",20,18,700,16);
        Caption(page,"All dates   /   Highest spending first",22,62,700);
        report=Grid(page,105,320);
        RefreshData();
    }

    TabPage Page(string title)
    {
        var page=new TabPage(title) {BackColor=Color.White};
        tabs.TabPages.Add(page);
        return page;
    }

    DataGridView Grid(Control page,int y,int height)
    {
        var grid=new DataGridView {
            ReadOnly=true,AllowUserToAddRows=false,AllowUserToDeleteRows=false,
            RowHeadersVisible=false,MultiSelect=false,BackgroundColor=Color.White,
            BorderStyle=BorderStyle.None,CellBorderStyle=DataGridViewCellBorderStyle.SingleHorizontal,
            SelectionMode=DataGridViewSelectionMode.FullRowSelect,
            AutoSizeColumnsMode=DataGridViewAutoSizeColumnsMode.Fill,
            EnableHeadersVisualStyles=false,ColumnHeadersHeight=35
        };
        grid.ColumnHeadersDefaultCellStyle.BackColor=navy;
        grid.ColumnHeadersDefaultCellStyle.ForeColor=Color.White;
        grid.DefaultCellStyle.SelectionBackColor=teal;
        grid.AlternatingRowsDefaultCellStyle.BackColor=Color.AliceBlue;
        grid.RowTemplate.Height=32;
        return Place(page,grid,21,y,824,height);
    }

    void BuildDashboard()
    {
        var page=Page("Dashboard");
        Caption(page,"Total spent  /  All dates",22,24,360);
        total=Caption(page,"",20,56,445,24);
        total.ForeColor=teal;
        count=Caption(page,"",470,58,370,15);
        Caption(page,"Latest expenses",21,139,300,15);
        ActionButton(page,"Add category",510,132,155,delegate { tabs.SelectedIndex=2; },navy);
        ActionButton(page,"Add expense",679,132,166,delegate { tabs.SelectedIndex=1; },teal);
        recent=Grid(page,190,235);
    }

    void BuildExpenses()
    {
        var page=Page("Expenses");
        Caption(page,"Description",21,20,230);
        Place(page,description,21,48,240,30);
        Caption(page,"Category",275,20,190);
        category.DropDownStyle=ComboBoxStyle.DropDownList;
        Place(page,category,275,48,190,30);
        Caption(page,"Amount (USD)",480,20,155);
        amount.DecimalPlaces=2;
        amount.Maximum=999999;
        Place(page,amount,480,48,150,30);
        Caption(page,"Date",646,20,190);
        date.Format=DateTimePickerFormat.Short;
        Place(page,date,646,48,199,30);
        ActionButton(page,"Save expense",21,100,160,delegate {
            if(category.SelectedIndex<0) throw new Exception("Add a category on the Categories tab first.");
            tracker.SaveExpense(expenseId,Convert.ToInt32(category.SelectedValue),description.Text,amount.Value,date.Value);
            RefreshData();
        },teal);
        ActionButton(page,"Clear",195,100,110,ClearExpense,navy);
        ActionButton(page,"Delete",730,100,115,delegate {
            if(ConfirmDelete(expenseId)) { tracker.DeleteExpense(expenseId); RefreshData(); }
        },Color.Firebrick);
        Caption(page,"Click a row to edit or delete it. Clear the form to start a new entry.",21,156,820);
        expenses=Grid(page,190,235);
        expenses.CellClick += (sender,e) => {
            if(e.RowIndex<0) return;
            var cells=expenses.Rows[e.RowIndex].Cells;
            expenseId=Convert.ToInt32(cells["Id"].Value);
            description.Text=cells["Description"].Value.ToString();
            category.SelectedValue=cells["CategoryId"].Value;
            amount.Value=decimal.Parse(cells["USD"].Value.ToString(),CultureInfo.InvariantCulture);
            date.Value=DateTime.ParseExact(cells["Date"].Value.ToString(),"yyyy-MM-dd",CultureInfo.InvariantCulture);
        };
    }

    void BuildCategories()
    {
        var page=Page("Categories");
        Caption(page,"Category name",21,22,300);
        Place(page,categoryName,21,57,295,30);
        ActionButton(page,"Save category",333,50,164,delegate {
            tracker.SaveCategory(categoryId,categoryName.Text);
            RefreshData();
        },teal);
        ActionButton(page,"Clear",510,50,105,ClearCategory,navy);
        ActionButton(page,"Delete",730,50,115,delegate {
            if(ConfirmDelete(categoryId)) { tracker.DeleteCategory(categoryId); RefreshData(); }
        },Color.Firebrick);
        Caption(page,"Try Food or Transport. Click a row to edit it. Clear the form to add another.",21,109,824);
        categories=Grid(page,150,275);
        categories.CellClick += (sender,e) => {
            if(e.RowIndex<0) return;
            var cells=categories.Rows[e.RowIndex].Cells;
            categoryId=Convert.ToInt32(cells["Id"].Value);
            categoryName.Text=cells["Name"].Value.ToString();
        };
    }

    bool ConfirmDelete(int id)
    {
        if(id==0) throw new Exception("Click a row first.");
        return MessageBox.Show(this,"Delete this entry?","Confirm",MessageBoxButtons.YesNo,
            MessageBoxIcon.Question,MessageBoxDefaultButton.Button2)==DialogResult.Yes;
    }

    void ClearCategory()
    {
        categoryId=0;
        categoryName.Clear();
        categories.ClearSelection();
    }

    void ClearExpense()
    {
        expenseId=0;
        description.Clear();
        amount.Value=0;
        date.Value=DateTime.Today;
        expenses.ClearSelection();
    }

    void Bind(DataGridView grid,DataTable data)
    {
        grid.DataSource=data;
        foreach(DataGridViewColumn column in grid.Columns)
        {
            if(column.Name.EndsWith("Id")) column.Visible=false;
            column.SortMode=DataGridViewColumnSortMode.NotSortable;
        }
        grid.ClearSelection();
    }

    void RefreshData()
    {
        DataTable names=tracker.Categories();
        Bind(categories,names);
        category.DisplayMember="Name";
        category.ValueMember="Id";
        category.DataSource=names.Copy();
        DataTable rows=tracker.Expenses();
        Bind(expenses,rows);
        DataTable latest=rows.Clone();
        for(int i=0;i<Math.Min(5,rows.Rows.Count);i++) latest.ImportRow(rows.Rows[i]);
        Bind(recent,latest);
        Bind(report,tracker.Report());
        decimal sum=0;
        foreach(DataRow row in rows.Rows)
            sum+=decimal.Parse(row["USD"].ToString(),CultureInfo.InvariantCulture);
        total.Text="$"+sum.ToString("N2",CultureInfo.InvariantCulture);
        count.Text=names.Rows.Count==0 ? "Start by adding a category" : "Expenses recorded   "+rows.Rows.Count;
        ClearExpense();
        ClearCategory();
    }
}
