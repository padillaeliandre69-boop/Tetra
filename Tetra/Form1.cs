using System;
using System.Data.SQLite;
using System.Drawing;
using System.IO;
using System.Windows.Forms;

namespace Tetra
{
    public partial class Form1 : Form
    {
        const int ROWS = 20;
        const int COLS = 10;
        const int SIZE = 25;

        int[,] board = new int[ROWS, COLS];
        Timer timer = new Timer();

        int x = 3, y = 0;
        int score = 0;
        int highScore = 0;

        int[,] currentBlock;
        Color currentColor;

        Random rng = new Random();
        string dbFile = "tetra.db";

        // Tetromino shapes (4x4)
        int[][,] shapes = new int[][,]
        {
            new int[,] { {1,1,1,1}, {0,0,0,0}, {0,0,0,0}, {0,0,0,0} }, // I
            new int[,] { {1,1}, {1,1} }, // O
            new int[,] { {0,1,0}, {1,1,1}, {0,0,0} }, // T
            new int[,] { {0,1,1}, {1,1,0}, {0,0,0} }, // S
            new int[,] { {1,1,0}, {0,1,1}, {0,0,0} }, // Z
            new int[,] { {1,0,0}, {1,1,1}, {0,0,0} }, // J
            new int[,] { {0,0,1}, {1,1,1}, {0,0,0} }  // L
        };

        Color[] colors = new Color[]
        {
            Color.Cyan, Color.Yellow, Color.Purple, Color.Green, Color.Red, Color.Blue, Color.Orange
        };

        public Form1()
        {
            InitializeComponent();
            DoubleBuffered = true;
            Width = COLS * SIZE + 16;
            Height = ROWS * SIZE + 80;

            InitDB();
            highScore = LoadHighScore();

            NewBlock();

            timer.Interval = 500;
            timer.Tick += GameTick;
            timer.Start();

            KeyDown += Form1_KeyDown;
        }

        void GameTick(object sender, EventArgs e)
        {
            MoveDown();
        }

        void MoveDown()
        {
            if (CanMove(currentBlock, x, y + 1))
                y++;
            else
            {
                LockBlock();
                score += 10;
                ClearLines();
                NewBlock();

                if (!CanMove(currentBlock, x, y))
                    GameOver();
            }
            Invalidate();
        }

        void QuickDrop()
        {
            while (CanMove(currentBlock, x, y + 1))
                y++;
            MoveDown();
        }

        void NewBlock()
        {
            int idx = rng.Next(shapes.Length);
            currentBlock = shapes[idx];
            currentColor = colors[idx];
            x = COLS / 2 - currentBlock.GetLength(1) / 2;
            y = 0;
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;

            // Draw board
            for (int r = 0; r < ROWS; r++)
            {
                for (int c = 0; c < COLS; c++)
                {
                    if (board[r, c] != 0)
                        g.FillRectangle(new SolidBrush(Color.Blue), c * SIZE, r * SIZE, SIZE - 1, SIZE - 1);
                }
            }

            // Draw current block
            for (int i = 0; i < currentBlock.GetLength(0); i++)
                for (int j = 0; j < currentBlock.GetLength(1); j++)
                    if (currentBlock[i, j] != 0)
                        g.FillRectangle(new SolidBrush(currentColor),
                            (x + j) * SIZE, (y + i) * SIZE, SIZE - 1, SIZE - 1);

            // Scores
            g.DrawString("Score: " + score, new Font("Arial", 12), Brushes.Black, 5, ROWS * SIZE + 5);
            g.DrawString("High Score: " + highScore, new Font("Arial", 12), Brushes.Black, 150, ROWS * SIZE + 5);
        }

        void Form1_KeyDown(object sender, KeyEventArgs e)
        {
            if (e.KeyCode == Keys.Left && CanMove(currentBlock, x - 1, y)) x--;
            if (e.KeyCode == Keys.Right && CanMove(currentBlock, x + 1, y)) x++;
            if (e.KeyCode == Keys.Down && CanMove(currentBlock, x, y + 1)) y++;
            if (e.KeyCode == Keys.Space) QuickDrop();
            if (e.KeyCode == Keys.Up) RotateBlock();

            Invalidate();
        }

        void RotateBlock()
        {
            int rows = currentBlock.GetLength(0);
            int cols = currentBlock.GetLength(1);
            int[,] rotated = new int[cols, rows];
            for (int i = 0; i < rows; i++)
                for (int j = 0; j < cols; j++)
                    rotated[j, rows - 1 - i] = currentBlock[i, j];

            if (CanMove(rotated, x, y))
                currentBlock = rotated;
        }

        bool CanMove(int[,] shape, int nx, int ny)
        {
            int rows = shape.GetLength(0);
            int cols = shape.GetLength(1);
            for (int i = 0; i < rows; i++)
                for (int j = 0; j < cols; j++)
                {
                    if (shape[i, j] == 0) continue;
                    int px = nx + j;
                    int py = ny + i;
                    if (px < 0 || px >= COLS || py < 0 || py >= ROWS) return false;
                    if (board[py, px] != 0) return false;
                }
            return true;
        }

        void LockBlock()
        {
            int rows = currentBlock.GetLength(0);
            int cols = currentBlock.GetLength(1);
            for (int i = 0; i < rows; i++)
                for (int j = 0; j < cols; j++)
                    if (currentBlock[i, j] != 0)
                        board[y + i, x + j] = 1;
        }

        void ClearLines()
        {
            for (int r = ROWS - 1; r >= 0; r--)
            {
                bool full = true;
                for (int c = 0; c < COLS; c++)
                    if (board[r, c] == 0) full = false;

                if (full)
                {
                    for (int rr = r; rr > 0; rr--)
                        for (int cc = 0; cc < COLS; cc++)
                            board[rr, cc] = board[rr - 1, cc];
                    for (int cc = 0; cc < COLS; cc++)
                        board[0, cc] = 0;
                    score += 100;
                    r++; // recheck same row
                }
            }
        }

        void GameOver()
        {
            timer.Stop();
            if (score > highScore) SaveHighScore(score);
            MessageBox.Show("Game Over\nScore: " + score + "\nHigh Score: " + Math.Max(score, highScore));
            Application.Restart();
        }

        // ===== SQLite DB =====
        void InitDB()
        {
            if (!File.Exists(dbFile))
            {
                SQLiteConnection.CreateFile(dbFile);
                using (var con = new SQLiteConnection("Data Source=" + dbFile))
                {
                    con.Open();
                    var cmd = new SQLiteCommand("CREATE TABLE HighScore(Id INTEGER PRIMARY KEY AUTOINCREMENT, Score INTEGER)", con);
                    cmd.ExecuteNonQuery();
                    new SQLiteCommand("INSERT INTO HighScore(Score) VALUES(0)", con).ExecuteNonQuery();
                }
            }
        }

        int LoadHighScore()
        {
            using (var con = new SQLiteConnection("Data Source=" + dbFile))
            {
                con.Open();
                var result = new SQLiteCommand("SELECT Score FROM HighScore WHERE Id=1", con).ExecuteScalar();
                return result == null ? 0 : Convert.ToInt32(result);
            }
        }

        void SaveHighScore(int s)
        {
            using (var con = new SQLiteConnection("Data Source=" + dbFile))
            {
                con.Open();
                var cmd = new SQLiteCommand("UPDATE HighScore SET Score=@s WHERE Id=1", con);
                cmd.Parameters.AddWithValue("@s", s);
                cmd.ExecuteNonQuery();
            }
        }
    }
}

