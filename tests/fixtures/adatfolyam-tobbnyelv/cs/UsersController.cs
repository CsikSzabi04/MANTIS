using System.Data.SqlClient;
using System.Diagnostics;
using Microsoft.AspNetCore.Mvc;

namespace Demo.Controllers
{
    [ApiController]
    [Route("api/[controller]")]
    public class UsersController : ControllerBase
    {
        private readonly string _cs = "Server=.;Database=app";
        private readonly AppDb _db;
        public UsersController(AppDb db) { _db = db; }

        [HttpGet("search")]
        public IActionResult Search(string name)
        {
            using (var conn = new SqlConnection(_cs))
            {
                var sql = "SELECT * FROM Users WHERE Name = '" + name + "'";
                var cmd = new SqlCommand(sql, conn); // RES: sql.injection
                var cmd2 = new SqlCommand("SELECT * FROM Users WHERE Name = @n", conn);
                cmd2.Parameters.AddWithValue("@n", name);
                return Ok();
            }
        }

        [HttpGet("{id}")]
        public IActionResult Get(int id)
        {
            var cmd = new SqlCommand("SELECT * FROM Users WHERE Id = " + id);
            return Ok(cmd);
        }

        [HttpGet("raw")]
        public IActionResult Raw([FromQuery] string order)
        {
            var rows = _db.Users.FromSqlRaw($"SELECT * FROM Users ORDER BY {order}"); // RES: sql.injection
            var ok = _db.Users.FromSql($"SELECT * FROM Users WHERE Name = {order}");
            return Ok(rows);
        }

        [HttpPost("ping")]
        public IActionResult Ping([FromBody] PingRequest req)
        {
            Process.Start("cmd.exe", "/c ping " + req.Host); // RES: inj.command
            var psi = new ProcessStartInfo();
            psi.FileName = "ping";
            psi.Arguments = req.Host; // RES: inj.command
            return Ok();
        }

        [HttpGet("file")]
        public IActionResult Download(string path)
        {
            var bytes = System.IO.File.ReadAllBytes("C:\\data\\" + path); // RES: inj.path
            var safe = System.IO.File.ReadAllBytes(Path.Combine("C:\\data", Path.GetFileName(path)));
            return File(bytes, "application/octet-stream");
        }

        [HttpGet("go")]
        public IActionResult Go(string returnUrl)
        {
            if (Url.IsLocalUrl(returnUrl)) return Redirect(returnUrl);
            return Redirect(returnUrl); // RES: inj.redirect
        }

        [HttpGet("hello")]
        public IActionResult Hello(string who)
        {
            Response.WriteAsync("<b>" + who + "</b>"); // RES: inj.xss
            return Ok(WebUtility.HtmlEncode(who));
        }

        private string Helper(string s) { return "x" + s; }
    }
}
