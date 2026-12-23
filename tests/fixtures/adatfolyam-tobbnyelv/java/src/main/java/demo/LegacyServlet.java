package demo;

import java.io.*;
import javax.servlet.http.*;

public class LegacyServlet extends HttpServlet {
    protected void doGet(HttpServletRequest request, HttpServletResponse response) throws IOException {
        String name = request.getParameter("name");
        PrintWriter out = response.getWriter();
        out.println("<p>Hello " + name + "</p>"); // RES: inj.xss
        String target = request.getParameter("to");
        response.sendRedirect(target); // RES: inj.redirect
        ObjectInputStream in = new ObjectInputStream(request.getInputStream()); // RES: inj.deserialize
    }
}
