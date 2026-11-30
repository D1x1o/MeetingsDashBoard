char[] letters = ['A','B','C','D','E','F','G','H','I','J','K','L','M','N','P','Q','R','S','T','U','V','W','X','Y','Z','0','1','2','3','4','6','7','8','9'];
Random rand = new Random();
string temp_id = "";
for  (int i = 1; i < 13; i++)
{
    temp_id += letters[rand.Next(0, 34)];
    if (i == 0 || i == 12) { continue; }
    if(i % 4 == 0)
    {
        temp_id += "-";
    }
}
Console.WriteLine(temp_id);