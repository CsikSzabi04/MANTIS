package demo;

import java.sql.*;
import javax.servlet.http.*;
import org.springframework.web.bind.annotation.*;

@RestController
public class OrderController {
    private Connection conn;
    private JdbcTemplate jdbcTemplate;

    @GetMapping("/orders")
    public String orders(@RequestParam String customer) throws Exception {
        Statement st = conn.createStatement();
        ResultSet rs = st.executeQuery("SELECT * FROM orders WHERE customer = '" + customer + "'"); // RES: sql.injection
        PreparedStatement ps = conn.prepareStatement("SELECT * FROM orders WHERE customer = ?");
        ps.setString(1, customer);
        return "ok";
    }

    @GetMapping("/orders/{id}")
    public String one(@PathVariable long id) {
        return jdbcTemplate.queryForObject("SELECT name FROM orders WHERE id = " + id, String.class);
    }

    @PostMapping("/export")
    public String export(@RequestParam String name) throws Exception {
        Runtime.getRuntime().exec("tar czf /tmp/" + name + ".tgz /data"); // RES: inj.command
        new ProcessBuilder("tar", "czf", "/tmp/out.tgz", "/data").start();
        return "redirect:" + name; // RES: inj.redirect
    }

    @GetMapping("/report")
    public String report(@RequestParam String file) throws Exception {
        String base = "/srv/reports/";
        return new String(Files.readAllBytes(Paths.get(base + file))); // RES: inj.path
    }

    @GetMapping("/check")
    public String check(@RequestParam String code) {
        if (code.matches("^[A-Z0-9]{6}$")) {
            return jdbcTemplate.queryForObject("SELECT name FROM codes WHERE code = '" + code + "'", String.class);
        }
        return "bad";
    }
}
