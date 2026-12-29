using System;
using System.Data;
using System.Security.Cryptography;

class Tracker
{
    readonly Database db;
    int userId;
    public Tracker(Database database)
    {
        db = database;
        db.Run(@"CREATE TABLE IF NOT EXISTS Users(
            Id INTEGER PRIMARY KEY, Username TEXT UNIQUE COLLATE NOCASE, Salt TEXT, PasswordHash TEXT)");
        db.Run(@"CREATE TABLE IF NOT EXISTS Categories(
            Id INTEGER PRIMARY KEY AUTOINCREMENT, UserId INTEGER NOT NULL REFERENCES Users(Id),
            Name TEXT NOT NULL COLLATE NOCASE, UNIQUE(UserId,Name))");
        db.Run(@"CREATE TABLE IF NOT EXISTS Expenses(
            Id INTEGER PRIMARY KEY AUTOINCREMENT, CategoryId INTEGER NOT NULL REFERENCES Categories(Id),
            Description TEXT NOT NULL, Cents INTEGER NOT NULL CHECK(Cents>0), SpentOn TEXT NOT NULL)");
    }

    string Hash(string password, byte[] salt)
    {
        using(var key = new Rfc2898DeriveBytes(password,salt,600000,HashAlgorithmName.SHA256))
            return Convert.ToBase64String(key.GetBytes(32));
    }

    public void Register(string name,string password)
    {
        if(name.Length < 2 || password.Trim().Length < 8)
            throw new Exception("Use at least 2 characters for your name and 8 for your password.");
        byte[] salt = new byte[16];
        using(var random = RandomNumberGenerator.Create()) random.GetBytes(salt);
        db.Run("INSERT OR IGNORE INTO Users(Username,Salt,PasswordHash) VALUES(?,?,?)",
            name,Convert.ToBase64String(salt),Hash(password,salt));
        if(db.Run("SELECT changes()").Rows[0][0].ToString()=="0")
            throw new Exception("That username is taken.");
    }

    public void Login(string name,string password)
    {
        userId = 0;
        DataTable users = db.Run("SELECT * FROM Users WHERE Username=?",name);
        if(users.Rows.Count>0)
        {
            DataRow user = users.Rows[0];
            byte[] salt = Convert.FromBase64String(user["Salt"].ToString());
            if(Hash(password,salt)==user["PasswordHash"].ToString())
            {
                userId = Convert.ToInt32(user["Id"]);
                return;
            }
        }
        throw new Exception("Check your username and password.");
    }

    public DataTable Categories()
    {
        return db.Run("SELECT Id,Name FROM Categories WHERE UserId=? ORDER BY Name",userId);
    }

    public void SaveCategory(int id,string name)
    {
        name = name.Trim();
        if(name=="") throw new Exception("Enter a category name.");
        if(db.Run("SELECT Id FROM Categories WHERE UserId=? AND Name=? AND Id<>?",userId,name,id).Rows.Count>0)
            throw new Exception("You already have this category.");
        if(id==0)
            db.Run("INSERT INTO Categories(UserId,Name) VALUES(?,?)",userId,name);
        else
            db.Run("UPDATE Categories SET Name=? WHERE Id=? AND UserId=?",name,id,userId);
    }

    public void DeleteCategory(int id)
    {
        if(db.Run("SELECT Id FROM Expenses WHERE CategoryId=?",id).Rows.Count>0)
            throw new Exception("Move or delete the expenses in this category first.");
        db.Run("DELETE FROM Categories WHERE Id=? AND UserId=?",id,userId);
    }

    // Store money as whole cents to avoid rounding errors.
    public void SaveExpense(int id,int category,string description,decimal amount,DateTime day)
    {
        if(description.Trim()=="") throw new Exception("Enter a description.");
        if(amount<=0 || amount>999999 || decimal.Round(amount,2)!=amount)
            throw new Exception("Enter a positive amount up to 999999 with up to two decimal places.");
        if(db.Run("SELECT Id FROM Categories WHERE Id=? AND UserId=?",category,userId).Rows.Count==0)
            throw new Exception("Choose a category first.");
        int cents = (int)(amount*100);
        string date = day.ToString("yyyy-MM-dd",System.Globalization.CultureInfo.InvariantCulture);
        if(id==0)
            db.Run("INSERT INTO Expenses(CategoryId,Description,Cents,SpentOn) VALUES(?,?,?,?)",
                category,description.Trim(),cents,date);
        else
            db.Run(@"UPDATE Expenses SET CategoryId=?,Description=?,Cents=?,SpentOn=?
                WHERE Id=? AND CategoryId IN (SELECT Id FROM Categories WHERE UserId=?)",
                category,description.Trim(),cents,date,id,userId);
    }

    public void DeleteExpense(int id)
    {
        db.Run("DELETE FROM Expenses WHERE Id=? AND CategoryId IN (SELECT Id FROM Categories WHERE UserId=?)",id,userId);
    }

    public DataTable Expenses()
    {
        return db.Run(@"SELECT e.Id,e.CategoryId,e.SpentOn AS Date,e.Description,c.Name AS Category,
            printf('%.2f',e.Cents/100.0) AS USD FROM Expenses e JOIN Categories c ON e.CategoryId=c.Id
            WHERE c.UserId=? ORDER BY e.SpentOn DESC,e.Id DESC",userId);
    }

    public DataTable Report()
    {
        return db.Run(@"SELECT c.Name AS Category,COUNT(e.Id) AS Entries,
            printf('%.2f',COALESCE(SUM(e.Cents),0)/100.0) AS USD
            FROM Categories c LEFT JOIN Expenses e ON c.Id=e.CategoryId
            WHERE c.UserId=? GROUP BY c.Id ORDER BY SUM(e.Cents) DESC,c.Name",userId);
    }
}
